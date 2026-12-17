using System.Collections.Concurrent;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace AttendancePayroll.Application.Authorization;

/// <summary>
/// Central RBAC + User-Override Permission Resolution Engine.
/// Priority:
/// 1. Developer Admin protected system access
/// 2. Explicit user Deny
/// 3. Explicit user Allow
/// 4. Union of active assigned role permissions
/// 5. Default Deny
/// </summary>
public sealed class PermissionService : IPermissionService
{
    private readonly IUserRepository _userRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IMemoryCache _cache;
    private readonly ISessionContext _sessionContext;

    private CancellationTokenSource _globalInvalidationTokenSource = new();
    private readonly object _invalidationLock = new();

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public PermissionService(
        IUserRepository userRepository,
        IPermissionRepository permissionRepository,
        IMemoryCache cache,
        ISessionContext sessionContext)
    {
        _userRepository = userRepository;
        _permissionRepository = permissionRepository;
        _cache = cache;
        _sessionContext = sessionContext;
    }

    public async Task<bool> HasPermissionAsync(Guid userId, string permissionCode)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(permissionCode))
            return false;

        var snapshot = await GetOrLoadSnapshotAsync(userId);
        if (!snapshot.IsActive || snapshot.IsLocked)
            return false;

        if (snapshot.IsDeveloperAdmin)
            return true;

        return snapshot.EffectivePermissions.Contains(permissionCode);
    }

    public async Task<IReadOnlyCollection<string>> GetUserPermissionsAsync(Guid userId)
    {
        if (userId == Guid.Empty)
            return Array.Empty<string>();

        var snapshot = await GetOrLoadSnapshotAsync(userId);
        if (!snapshot.IsActive || snapshot.IsLocked)
            return Array.Empty<string>();

        return snapshot.EffectivePermissions;
    }

    public async Task<bool> CanAccessModuleAsync(Guid userId, string moduleCode)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(moduleCode))
            return false;

        var snapshot = await GetOrLoadSnapshotAsync(userId);
        if (!snapshot.IsActive || snapshot.IsLocked)
            return false;

        // Only allow accessing modules that are actually implemented in the current phase
        if (!snapshot.ImplementedModules.Contains(moduleCode))
            return false;

        if (snapshot.IsDeveloperAdmin)
            return true;

        return snapshot.AccessibleModules.Contains(moduleCode);
    }

    public async Task<bool> IsDeveloperAdminAsync(Guid userId, CancellationToken ct = default)
    {
        if (userId == Guid.Empty)
            return false;

        var snapshot = await GetOrLoadSnapshotAsync(userId, ct);
        return snapshot.IsActive && !snapshot.IsLocked && snapshot.IsDeveloperAdmin;
    }

    public async Task EnsurePermissionAsync(Guid userId, string permissionCode, CancellationToken ct = default)
    {
        var allowed = await HasPermissionAsync(userId, permissionCode);
        if (!allowed)
        {
            throw new UnauthorizedOperationException(
                $"Access denied. Missing required permission '{permissionCode}'.",
                permissionCode);
        }
    }

    public async Task RefreshPermissionsAsync(Guid userId)
    {
        _cache.Remove(GetCacheKey(userId));
        var snapshot = await GetOrLoadSnapshotAsync(userId);

        if (_sessionContext.CurrentUser is { } current && current.UserId == userId)
        {
            _sessionContext.UpdatePermissions(snapshot.EffectivePermissions);
        }
    }

    public void InvalidateAllCaches()
    {
        lock (_invalidationLock)
        {
            var old = _globalInvalidationTokenSource;
            _globalInvalidationTokenSource = new CancellationTokenSource();
            old.Cancel();
            old.Dispose();
        }
    }

    private async Task<UserPermissionSnapshot> GetOrLoadSnapshotAsync(Guid userId, CancellationToken ct = default)
    {
        var cacheKey = GetCacheKey(userId);
        if (_cache.TryGetValue(cacheKey, out UserPermissionSnapshot? cached) && cached is not null)
        {
            return cached;
        }

        var user = await _userRepository.GetByIdAsync(userId, includeRoles: true, includePermissions: true, ct: ct);
        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        var implementedModules = allPermissions
            .Where(p => p.IsModuleImplemented)
            .Select(p => p.ModuleCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (user is null)
        {
            var empty = new UserPermissionSnapshot(false, false, false,
                new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                implementedModules);
            SetCache(cacheKey, empty);
            return empty;
        }

        var activeRoles = user.UserRoles
            .Where(ur => ur.Role is not null && ur.Role.IsActive)
            .Select(ur => ur.Role)
            .ToList();

        var isDeveloperAdmin = user.IsProtectedSystemAccount ||
            activeRoles.Any(r =>
                r.RoleId == SystemRoles.DeveloperAdminRoleId ||
                string.Equals(r.Name, SystemRoles.DeveloperAdmin, StringComparison.OrdinalIgnoreCase));

        var effectivePermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (isDeveloperAdmin)
        {
            // Priority 1: Developer Admin has full protected system access
            foreach (var perm in allPermissions)
            {
                effectivePermissions.Add(perm.Code);
            }
        }
        else
        {
            // Priority 4: Union of permissions granted by all active roles
            var roleGrantedIds = activeRoles
                .SelectMany(r => r.RolePermissions)
                .Select(rp => rp.PermissionId)
                .ToHashSet();

            // Index explicit user overrides by PermissionId
            var overridesByPermId = user.UserPermissions
                .ToDictionary(up => up.PermissionId, up => up.OverrideState);

            foreach (var perm in allPermissions)
            {
                if (overridesByPermId.TryGetValue(perm.PermissionId, out var overrideState))
                {
                    // Priority 2: Explicit user Deny
                    if (overrideState == PermissionOverrideState.Deny)
                        continue;

                    // Priority 3: Explicit user Allow
                    if (overrideState == PermissionOverrideState.Allow)
                    {
                        effectivePermissions.Add(perm.Code);
                        continue;
                    }
                }

                // Priority 4: Inherited from role union; Priority 5: Default Deny
                if (roleGrantedIds.Contains(perm.PermissionId))
                {
                    effectivePermissions.Add(perm.Code);
                }
            }
        }

        // Compute accessible implemented modules (user must have at least one effective permission in that module, typically *.VIEW)
        var accessibleModules = allPermissions
            .Where(p => p.IsModuleImplemented && effectivePermissions.Contains(p.Code))
            .Select(p => p.ModuleCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var snapshot = new UserPermissionSnapshot(
            user.IsActive,
            user.IsLocked,
            isDeveloperAdmin,
            effectivePermissions,
            accessibleModules,
            implementedModules);

        SetCache(cacheKey, snapshot);
        return snapshot;
    }

    private void SetCache(string cacheKey, UserPermissionSnapshot snapshot)
    {
        CancellationToken token;
        lock (_invalidationLock)
        {
            token = _globalInvalidationTokenSource.Token;
        }

        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheDuration
        };
        options.AddExpirationToken(new CancellationChangeToken(token));
        _cache.Set(cacheKey, snapshot, options);
    }

    private static string GetCacheKey(Guid userId) => $"UserPermissions::{userId:N}";

    private sealed record UserPermissionSnapshot(
        bool IsActive,
        bool IsLocked,
        bool IsDeveloperAdmin,
        HashSet<string> EffectivePermissions,
        HashSet<string> AccessibleModules,
        HashSet<string> ImplementedModules);
}

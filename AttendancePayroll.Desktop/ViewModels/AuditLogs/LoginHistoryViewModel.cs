using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;

namespace AttendancePayroll.Desktop.ViewModels.AuditLogs;

public sealed class LoginHistoryViewModel : BaseViewModel
{
    private readonly ILoginHistoryService _loginHistoryService;
    private readonly ISessionContext _sessionContext;
    private readonly NotificationService _notifications;

    private string _usernameSearch = string.Empty;
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private string _selectedStatus = "All";
    private int _pageNumber = 1;
    private int _totalPages = 1;
    private int _totalCount;

    public LoginHistoryViewModel(
        ILoginHistoryService loginHistoryService,
        ISessionContext sessionContext,
        NotificationService notifications)
    {
        _loginHistoryService = loginHistoryService;
        _sessionContext = sessionContext;
        _notifications = notifications;

        SearchCommand = new AsyncRelayCommand(() => { PageNumber = 1; return LoadHistoryAsync(); }, () => !IsBusy, HandleError);
        ClearFiltersCommand = new AsyncRelayCommand(ClearFiltersAsync, () => !IsBusy, HandleError);
        PreviousPageCommand = new AsyncRelayCommand(() => { if (PageNumber > 1) PageNumber--; return LoadHistoryAsync(); }, () => PageNumber > 1 && !IsBusy, HandleError);
        NextPageCommand = new AsyncRelayCommand(() => { if (PageNumber < TotalPages) PageNumber++; return LoadHistoryAsync(); }, () => PageNumber < TotalPages && !IsBusy, HandleError);
    }

    public ObservableCollection<LoginHistoryDto> Entries { get; } = new();
    public IReadOnlyList<string> StatusOptions { get; } = ["All", "Successful", "Failed"];

    public string UsernameSearch { get => _usernameSearch; set => SetProperty(ref _usernameSearch, value); }
    public DateTime? FromDate { get => _fromDate; set => SetProperty(ref _fromDate, value); }
    public DateTime? ToDate { get => _toDate; set => SetProperty(ref _toDate, value); }
    public string SelectedStatus { get => _selectedStatus; set => SetProperty(ref _selectedStatus, value); }
    public int PageNumber { get => _pageNumber; set => SetProperty(ref _pageNumber, value); }
    public int TotalPages { get => _totalPages; private set => SetProperty(ref _totalPages, value); }
    public int TotalCount { get => _totalCount; private set => SetProperty(ref _totalCount, value); }

    public ICommand SearchCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand PreviousPageCommand { get; }
    public ICommand NextPageCommand { get; }

    public override Task InitializeAsync() => LoadHistoryAsync();

    public async Task LoadHistoryAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            bool? successOnly = SelectedStatus switch
            {
                "Successful" => true,
                "Failed" => false,
                _ => null
            };

            var filter = new LoginHistoryFilterDto(
                UsernameSearch: string.IsNullOrWhiteSpace(UsernameSearch) ? null : UsernameSearch.Trim(),
                FromUtc: FromDate?.Date.ToUniversalTime(),
                ToUtc: ToDate?.Date.AddDays(1).AddTicks(-1).ToUniversalTime(),
                SuccessOnly: successOnly,
                PageNumber: PageNumber,
                PageSize: 25);

            var result = await _loginHistoryService.GetLoginHistoryAsync(RequireCurrentUserId(_sessionContext), filter);
            Entries.Clear();
            foreach (var item in result.Items) Entries.Add(item);

            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            ((AsyncRelayCommand)PreviousPageCommand).RaiseCanExecuteChanged();
            ((AsyncRelayCommand)NextPageCommand).RaiseCanExecuteChanged();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task ClearFiltersAsync()
    {
        UsernameSearch = string.Empty;
        FromDate = null;
        ToDate = null;
        SelectedStatus = "All";
        PageNumber = 1;
        return LoadHistoryAsync();
    }

    private void HandleError(Exception ex)
    {
        ErrorMessage = ex.Message;
        _notifications.ShowError(ex.Message);
        IsBusy = false;
    }
}

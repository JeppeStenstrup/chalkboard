using System.Globalization;
using Chalkboard.Core.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Chalkboard.Components;

public partial class CbDatePicker : CbComponentBase
{
    private static readonly string[] MondayFirstWeekdays = ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"];
    private static readonly string[] SundayFirstWeekdays = ["Su", "Mo", "Tu", "We", "Th", "Fr", "Sa"];

    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string> ValueChanged { get; set; }
    [Parameter] public DateFormatPreference DateFormat { get; set; } = DateFormatPreference.Ymd;
    [Parameter] public string? TodayIso { get; set; }
    [Parameter] public IReadOnlyCollection<string>? HighlightedDates { get; set; }
    [Parameter] public string AriaLabel { get; set; } = "Date";
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public CbSize Size { get; set; } = CbSize.Sm;

    private string? _lastSyncedValue;
    private DateFormatPreference _lastSyncedFormat;
    private string _inputText = string.Empty;
    private bool _isInvalid;
    private bool _isOpen;
    private int _viewYear;
    private int _viewMonth;
    private HashSet<string>? _highlightSet;
    private IReadOnlyCollection<string>? _lastHighlightedRef;

    private DateOnly TodayDate =>
        DateFormatPreferenceExtensions.TryParseCanonicalDate(TodayIso, out var today)
            ? today
            : DateOnly.FromDateTime(DateTime.UtcNow);

    private DateOnly? SelectedDate =>
        DateFormatPreferenceExtensions.TryParseCanonicalDate(Value, out var parsed)
            ? parsed
            : null;

    private IReadOnlyList<string> WeekdayLabels =>
        DateFormat.StartsWeekOnMonday() ? MondayFirstWeekdays : SundayFirstWeekdays;

    private string MonthYearLabel =>
        new DateOnly(_viewYear, _viewMonth, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_lastHighlightedRef, HighlightedDates))
        {
            _lastHighlightedRef = HighlightedDates;
            _highlightSet = HighlightedDates is { Count: > 0 }
                ? new HashSet<string>(HighlightedDates, StringComparer.Ordinal)
                : null;
        }

        var valueChanged = !string.Equals(_lastSyncedValue, Value, StringComparison.Ordinal);
        var formatChanged = _lastSyncedFormat != DateFormat;

        if (valueChanged || formatChanged || _viewYear == 0)
        {
            _lastSyncedValue = Value;
            _lastSyncedFormat = DateFormat;
            _isInvalid = false;

            if (SelectedDate is { } selected)
            {
                _inputText = DateFormat.Format(selected);
                if (valueChanged || _viewYear == 0)
                {
                    _viewYear = selected.Year;
                    _viewMonth = selected.Month;
                }
            }
            else
            {
                _inputText = string.Empty;
                if (_viewYear == 0)
                {
                    var today = TodayDate;
                    _viewYear = today.Year;
                    _viewMonth = today.Month;
                }
            }
        }
    }

    private void TogglePopover()
    {
        if (Disabled) return;
        _isOpen = !_isOpen;
        if (_isOpen)
        {
            var anchor = SelectedDate ?? TodayDate;
            _viewYear = anchor.Year;
            _viewMonth = anchor.Month;
        }
    }

    private void Close() => _isOpen = false;

    private void StepMonth(int deltaMonths)
    {
        var next = new DateOnly(_viewYear, _viewMonth, 1).AddMonths(deltaMonths);
        _viewYear = next.Year;
        _viewMonth = next.Month;
    }

    private void HandleTextInput(ChangeEventArgs e)
    {
        _inputText = e.Value?.ToString() ?? string.Empty;
        _isInvalid = false;
    }

    private async Task HandleTextChangeAsync(ChangeEventArgs e)
    {
        var raw = e.Value?.ToString() ?? _inputText;
        _inputText = raw;

        if (DateFormat.TryParseInput(raw, out var parsed))
        {
            _isInvalid = false;
            await CommitDateAsync(parsed);
        }
        else if (string.IsNullOrWhiteSpace(raw))
        {
            _isInvalid = false;
            if (SelectedDate is { } existing)
                _inputText = DateFormat.Format(existing);
        }
        else
        {
            _isInvalid = true;
        }
    }

    private void HandleKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
        {
            _isOpen = false;
            _isInvalid = false;
            if (SelectedDate is { } selected)
                _inputText = DateFormat.Format(selected);
        }
    }

    private async Task SelectDateAsync(DateOnly date)
    {
        _isOpen = false;
        _isInvalid = false;
        await CommitDateAsync(date);
    }

    private async Task SelectTodayAsync() => await SelectDateAsync(TodayDate);

    private async Task CommitDateAsync(DateOnly date)
    {
        var iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        _inputText = DateFormat.Format(date);
        _lastSyncedValue = iso;
        _viewYear = date.Year;
        _viewMonth = date.Month;
        await ValueChanged.InvokeAsync(iso);
    }

    private List<CalendarCell> BuildCalendarCells()
    {
        var firstOfMonth = new DateOnly(_viewYear, _viewMonth, 1);
        var startDayOfWeek = DateFormat.StartsWeekOnMonday() ? DayOfWeek.Monday : DayOfWeek.Sunday;
        var offset = ((int)firstOfMonth.DayOfWeek - (int)startDayOfWeek + 7) % 7;
        var gridStart = firstOfMonth.AddDays(-offset);

        var selected = SelectedDate;
        var today = TodayDate;
        var cells = new List<CalendarCell>(42);

        for (var i = 0; i < 42; i++)
        {
            var d = gridStart.AddDays(i);
            var iso = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            cells.Add(new CalendarCell(
                Date: d,
                IsCurrentMonth: d.Month == _viewMonth && d.Year == _viewYear,
                IsSelected: selected.HasValue && selected.Value == d,
                IsToday: d == today,
                HasHighlight: _highlightSet is not null && _highlightSet.Contains(iso)));
        }

        return cells;
    }

    private readonly record struct CalendarCell(
        DateOnly Date,
        bool IsCurrentMonth,
        bool IsSelected,
        bool IsToday,
        bool HasHighlight);
}

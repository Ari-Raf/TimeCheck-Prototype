namespace TimeCheck.Web.Capture;

/// <summary>
/// A whole week of one employee's timesheet, arranged as the grid on the
/// Capture screen: rows down the side, Monday to Sunday across the top.
/// </summary>
public class TimesheetWeek
{
    public DateTime WeekStart { get; private set; }
    public List<TimesheetRow> Rows { get; } = new();

    public decimal[] DayTotals => Enumerable.Range(0, 7)
        .Select(day => Rows.Sum(row => row.Cells[day].TotalHours))
        .ToArray();

    public decimal TotalHours => Rows.Sum(row => row.TotalHours);
    public decimal DraftHours => Rows.Sum(row => row.Cells.Sum(cell => cell.DraftHours));
    public decimal ConfirmedHours => Rows.Sum(row => row.Cells.Sum(cell => cell.ConfirmedHours));

    /// <summary>
    /// Turns the flat list of timesheet lines from the database (one per day)
    /// into grid rows (one per project / phase / task / labor code).
    /// </summary>
    public static TimesheetWeek Build(DateTime weekStart, List<WeekEntry> entries)
    {
        var week = new TimesheetWeek { WeekStart = weekStart };

        // Lines that share project, phase, task and labor code belong on the same row.
        var lineGroups = entries.GroupBy(entry => (entry.ProjectId, entry.PhaseId, entry.TaskId, entry.LaborCodeId));

        foreach (var lines in lineGroups)
        {
            var first = lines.First();
            var row = new TimesheetRow
            {
                ProjectId = first.ProjectId,
                ProjectNumber = first.ProjectNumber,
                ProjectName = first.ProjectName,
                PhaseId = first.PhaseId,
                PhaseCode = first.PhaseCode,
                PhaseName = first.PhaseName,
                TaskId = first.TaskId,
                TaskCode = first.TaskCode,
                TaskName = first.TaskName,
                LaborCodeId = first.LaborCodeId,
                LaborCode = first.LaborCode,
                AllApproved = lines.All(line => line.Status == "Approved")
            };

            foreach (var line in lines)
            {
                var dayIndex = (line.WorkDate.Date - weekStart.Date).Days;   // 0 = Monday
                var cell = row.Cells[dayIndex];

                if (line.Status == "Draft")
                {
                    cell.DraftHours += line.Hours;
                    cell.HasDraft = true;

                    // A Draft line is one of three things: a suggestion nobody
                    // has confirmed yet, a line a project manager sent back
                    // (it has the flag's reason with it), or a line the
                    // employee added by hand and has not confirmed yet.
                    if (line.Source == "Suggested")
                    {
                        row.SuggestedFromCalendar |= line.SuggestedFrom == "Calendar";
                        row.SuggestedFromAssignment |= line.SuggestedFrom == "Assignment";
                    }
                    else if (line.SentBackReason != null)
                    {
                        row.SentBack = true;
                        row.SentBackReason ??= line.SentBackReason;
                    }
                    else
                    {
                        row.AddedByHand = true;
                    }
                }
                else
                {
                    cell.ConfirmedHours += line.Hours;
                }

                if (!string.IsNullOrWhiteSpace(line.Comment))
                {
                    cell.Comments.Add(line.Comment);
                }
            }

            week.Rows.Add(row);
        }

        return week;
    }
}

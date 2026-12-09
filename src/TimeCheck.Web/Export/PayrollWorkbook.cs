using ClosedXML.Excel;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Export;

/// <summary>
/// Builds the payroll summary as an Excel file with ClosedXML. Two sheets:
/// a one-line-per-employee summary, and the detail behind it.
/// </summary>
public static class PayrollWorkbook
{
    public static byte[] Build(string firmName, DateTime from, DateTime to,
                               List<PayrollRow> summary, List<PayrollDetailRow> detail)
    {
        using var workbook = new XLWorkbook();

        AddSummarySheet(workbook, firmName, from, to, summary);
        AddDetailSheet(workbook, detail);

        // Work the totals out before saving, so viewers that do not calculate
        // formulas themselves (file previews, for example) still show them.
        using var stream = new MemoryStream();
        workbook.SaveAs(stream, new SaveOptions { EvaluateFormulasBeforeSaving = true });
        return stream.ToArray();
    }

    private static void AddSummarySheet(XLWorkbook workbook, string firmName, DateTime from, DateTime to,
                                        List<PayrollRow> rows)
    {
        var sheet = workbook.Worksheets.Add("Payroll summary");

        sheet.Cell(1, 1).Value = firmName;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(2, 1).Value = "Payroll summary";
        sheet.Cell(3, 1).Value = $"Period: {Display.Date(from)} to {Display.Date(to)}";
        sheet.Cell(4, 1).Value = "Approved hours with no open audit flag only. Prototype on synthetic data.";

        const int headerRow = 6;
        var headers = new[] { "Employee number", "Employee", "Project hours", "Overhead hours", "Total hours" };
        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(headerRow, column + 1).Value = headers[column];
        }
        StyleHeader(sheet.Range(headerRow, 1, headerRow, headers.Length));

        var rowNumber = headerRow + 1;
        foreach (var row in rows)
        {
            sheet.Cell(rowNumber, 1).Value = row.EmployeeNumber;
            sheet.Cell(rowNumber, 2).Value = row.EmployeeName;
            sheet.Cell(rowNumber, 3).Value = row.ProjectHours;
            sheet.Cell(rowNumber, 4).Value = row.OverheadHours;
            sheet.Cell(rowNumber, 5).Value = row.TotalHours;
            rowNumber++;
        }

        // Totals as real Excel formulas, so they still add up if someone edits a cell.
        if (rows.Count > 0)
        {
            var firstDataRow = headerRow + 1;
            var lastDataRow = rowNumber - 1;

            sheet.Cell(rowNumber, 2).Value = "Total";
            sheet.Cell(rowNumber, 3).FormulaA1 = $"SUM(C{firstDataRow}:C{lastDataRow})";
            sheet.Cell(rowNumber, 4).FormulaA1 = $"SUM(D{firstDataRow}:D{lastDataRow})";
            sheet.Cell(rowNumber, 5).FormulaA1 = $"SUM(E{firstDataRow}:E{lastDataRow})";
            sheet.Range(rowNumber, 1, rowNumber, 5).Style.Font.Bold = true;
            sheet.Range(rowNumber, 1, rowNumber, 5).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }

        sheet.Range(headerRow + 1, 3, rowNumber, 5).Style.NumberFormat.Format = "0.00";
        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns().AdjustToContents();
        sheet.Column(1).Width = 18;   // the long title lines sit in column A; do not let them stretch it
    }

    private static void AddDetailSheet(XLWorkbook workbook, List<PayrollDetailRow> rows)
    {
        var sheet = workbook.Worksheets.Add("Hours by project");

        var headers = new[] { "Employee number", "Employee", "Project", "Project name", "Phase", "Task", "Labor code", "Hours" };
        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
        }
        StyleHeader(sheet.Range(1, 1, 1, headers.Length));

        var rowNumber = 2;
        foreach (var row in rows)
        {
            sheet.Cell(rowNumber, 1).Value = row.EmployeeNumber;
            sheet.Cell(rowNumber, 2).Value = row.EmployeeName;
            sheet.Cell(rowNumber, 3).Value = row.ProjectNumber;
            sheet.Cell(rowNumber, 4).Value = row.ProjectName;
            sheet.Cell(rowNumber, 5).Value = row.PhaseCode;
            sheet.Cell(rowNumber, 6).Value = row.TaskName;
            sheet.Cell(rowNumber, 7).Value = row.LaborCode;
            sheet.Cell(rowNumber, 8).Value = row.Hours;
            rowNumber++;
        }

        sheet.Column(8).Style.NumberFormat.Format = "0.00";
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

    private static void StyleHeader(IXLRange header)
    {
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF1F5");
        header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
    }
}

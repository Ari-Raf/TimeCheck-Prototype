using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Export;

/// <summary>
/// Lays out one project's draft invoice as a PDF with QuestPDF.
///
/// QuestPDF describes a page from the outside in: a page has a header,
/// content and footer; the content is a column of items; an item can be a
/// table, and so on. Reading this file top to bottom is reading the invoice
/// top to bottom.
/// </summary>
public static class DraftInvoicePdf
{
    // Ontario HST. A real system would take the tax rate from the client's
    // billing terms; a prototype only needs the page to add up.
    private const decimal HstRate = 0.13m;

    private const string RuleColor = "#C9CED6";
    private const string MutedColor = "#5F6B7A";

    public static byte[] Build(string firmName, DraftInvoice invoice)
    {
        var subtotal = invoice.Lines.Sum(line => line.Amount);
        var hst = Math.Round(subtotal * HstRate, 2);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(40);
                page.DefaultTextStyle(style => style.FontSize(10));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Text(firmName).FontSize(14).SemiBold();
                    row.ConstantItem(160).AlignRight().Text("DRAFT INVOICE").FontSize(14).SemiBold();
                });

                page.Content().PaddingTop(16).Column(column =>
                {
                    column.Spacing(14);

                    // Who and what the invoice is for.
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("Bill to").FontColor(MutedColor);
                            left.Item().Text(invoice.Project.ClientName).SemiBold();
                        });
                        row.RelativeItem().Column(right =>
                        {
                            right.Item().Text("Project").FontColor(MutedColor);
                            right.Item().Text($"{invoice.Project.ProjectNumber}  {invoice.Project.ProjectName}").SemiBold();
                            right.Item().Text($"Project manager: {invoice.Project.ProjectManagerName}");
                            right.Item().Text($"Billing period: {Display.Date(invoice.From)} to {Display.Date(invoice.To)}");
                            right.Item().Text($"Prepared: {Display.Date(DateTime.Today)}");
                        });
                    });

                    // Hours by labor code, with rates.
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(60);    // labor code
                            columns.RelativeColumn();      // description
                            columns.ConstantColumn(70);    // hours
                            columns.ConstantColumn(80);    // rate
                            columns.ConstantColumn(90);    // amount
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("Labor code");
                            header.Cell().Element(HeaderCell).Text("Description");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Hours");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Rate");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Amount");
                        });

                        foreach (var line in invoice.Lines)
                        {
                            table.Cell().Element(BodyCell).Text(line.LaborCode);
                            table.Cell().Element(BodyCell).Text(line.LaborCodeDescription);
                            table.Cell().Element(BodyCell).AlignRight().Text(line.Hours.ToString("0.00"));
                            table.Cell().Element(BodyCell).AlignRight().Text(Display.DollarsAndCents(line.HourlyRate));
                            table.Cell().Element(BodyCell).AlignRight().Text(Display.DollarsAndCents(line.Amount));
                        }

                        // Totals, lined up under the Hours and Amount columns.
                        table.Cell().ColumnSpan(2).Element(TotalCell).Text("Subtotal").SemiBold();
                        table.Cell().Element(TotalCell).AlignRight().Text(invoice.Lines.Sum(line => line.Hours).ToString("0.00")).SemiBold();
                        table.Cell().Element(TotalCell).Text("");
                        table.Cell().Element(TotalCell).AlignRight().Text(Display.DollarsAndCents(subtotal)).SemiBold();

                        table.Cell().ColumnSpan(4).PaddingVertical(3).PaddingHorizontal(4).Text($"HST ({HstRate:P0})");
                        table.Cell().PaddingVertical(3).PaddingHorizontal(4).AlignRight().Text(Display.DollarsAndCents(hst));

                        table.Cell().ColumnSpan(4).Element(TotalCell).Text("Total due").FontSize(12).SemiBold();
                        table.Cell().Element(TotalCell).AlignRight().Text(Display.DollarsAndCents(subtotal + hst)).FontSize(12).SemiBold();
                    });

                    // The same hours again, by phase, because that is how a
                    // project manager checks an invoice against the budget.
                    column.Item().Text("Summary by phase").SemiBold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(60);
                            columns.RelativeColumn();
                            columns.ConstantColumn(70);
                            columns.ConstantColumn(90);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("Phase");
                            header.Cell().Element(HeaderCell).Text("Name");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Hours");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Amount");
                        });

                        foreach (var phase in invoice.Phases)
                        {
                            table.Cell().Element(BodyCell).Text(phase.PhaseCode);
                            table.Cell().Element(BodyCell).Text(phase.PhaseName);
                            table.Cell().Element(BodyCell).AlignRight().Text(phase.Hours.ToString("0.00"));
                            table.Cell().Element(BodyCell).AlignRight().Text(Display.DollarsAndCents(phase.Amount));
                        }
                    });

                    // What the audit kept off this invoice.
                    if (invoice.Project.HeldHours > 0)
                    {
                        column.Item().Border(1).BorderColor(RuleColor).Padding(8).Text(
                            $"Not included: {invoice.Project.HeldHours:0.00} hours ({Display.DollarsAndCents(invoice.Project.HeldAmount)}) "
                            + "in this period are still waiting for approval or have an open audit flag. "
                            + "They will appear on a later invoice once resolved.");
                    }
                });

                page.Footer().Column(footer =>
                {
                    footer.Item().LineHorizontal(1).LineColor(RuleColor);
                    footer.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text("Draft for project manager review. Produced by TimeCheck, a prototype running on synthetic data. Not a tax invoice.")
                            .FontSize(8).FontColor(MutedColor);
                        row.ConstantItem(60).AlignRight().Text(text =>
                        {
                            text.DefaultTextStyle(style => style.FontSize(8).FontColor(MutedColor));
                            text.Span("Page ");
                            text.CurrentPageNumber();
                            text.Span(" of ");
                            text.TotalPages();
                        });
                    });
                });
            });
        });

        return document.GeneratePdf();
    }

    // The three kinds of table cell, so the padding and lines are set once.
    private static IContainer HeaderCell(IContainer cell)
    {
        return cell.BorderBottom(1).BorderColor(RuleColor).Background("#EEF1F5").PaddingVertical(4).PaddingHorizontal(4)
                   .DefaultTextStyle(style => style.SemiBold());
    }

    private static IContainer BodyCell(IContainer cell)
    {
        return cell.BorderBottom(1).BorderColor("#E3E6EA").PaddingVertical(3).PaddingHorizontal(4);
    }

    private static IContainer TotalCell(IContainer cell)
    {
        return cell.BorderTop(1).BorderColor(RuleColor).PaddingVertical(4).PaddingHorizontal(4);
    }
}

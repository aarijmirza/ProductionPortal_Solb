param([switch]$Preview, [switch]$TestSend)
$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot 'ProductionPortal_Solb\bin'
foreach ($assembly in 'DAL', 'BAL', 'itextsharp') {
    [Reflection.Assembly]::LoadFrom((Join-Path $bin "$assembly.dll")) | Out-Null
}
$riyadh = [TimeZoneInfo]::FindSystemTimeZoneById('Arab Standard Time')
$sendDate = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $riyadh).Date
$date = $sendDate.AddDays(-1)
$state = Join-Path $env:LOCALAPPDATA 'SolbPortal\FGReportMail'
New-Item -ItemType Directory -Path $state -Force | Out-Null
$stamp = Join-Path $state ($sendDate.ToString('yyyyMMdd') + '.sent')
$lock = [IO.File]::Open("$stamp.lock", 'OpenOrCreate', 'ReadWrite', 'None')
$pdf = Join-Path $state ('Production_Dispatch_Stock_' + $date.ToString('yyyyMMdd') + '.pdf')

function Format-Tons($value) {
    if ($null -eq $value) { return '-' }
    return ([decimal]$value).ToString('N2', [Globalization.CultureInfo]::InvariantCulture)
}

function Add-Cell($table, [string]$value, $font, [int]$columns = 1, [int]$rows = 1, $background = $null) {
    $cell = [iTextSharp.text.pdf.PdfPCell]::new([iTextSharp.text.Phrase]::new($value, $font))
    $cell.Colspan = $columns
    $cell.Rowspan = $rows
    $cell.HorizontalAlignment = 1
    $cell.VerticalAlignment = 5
    $cell.Padding = 7
    if ($background) { $cell.BackgroundColor = $background }
    $table.AddCell($cell) | Out-Null
}

try {
    if (!$Preview -and !$TestSend -and (Test-Path -LiteralPath $stamp)) { return }
    $report = [BAL.Repositories.ExecutiveDashboardRepository]::new().GetExecutiveFGReport($date)
    if ($report.Rows.Count -ne 7) { throw 'The report did not return all seven plant/product rows.' }
    $culture = [Globalization.CultureInfo]::InvariantCulture
    $reportDay = $report.ReportDate.ToString('dddd, dd MMM yyyy', $culture)
    $productionDay = $report.ProductionDate.ToString('dd MMM yyyy', $culture)
    $monthStart = $report.ProductionDate.AddDays(1 - $report.ProductionDate.Day).ToString('dd MMM', $culture)
    $period = "$monthStart - $productionDay"
    $stream = [IO.File]::Create($pdf)
    $document = [iTextSharp.text.Document]::new([iTextSharp.text.PageSize]::A4.Rotate(), 25, 25, 25, 25)
    try {
        [iTextSharp.text.pdf.PdfWriter]::GetInstance($document, $stream) | Out-Null
        $document.Open()
        $normal = [iTextSharp.text.FontFactory]::GetFont('Helvetica', [single]10)
        $bold = [iTextSharp.text.FontFactory]::GetFont('Helvetica-Bold', [single]10)
        $white = [iTextSharp.text.FontFactory]::GetFont('Helvetica-Bold', [single]10, [iTextSharp.text.BaseColor]::WHITE)
        $maroon = [iTextSharp.text.BaseColor]::new(139, 10, 46)
        $gray = [iTextSharp.text.BaseColor]::new(230, 230, 230)
        $hero = [iTextSharp.text.pdf.PdfPTable]::new([single[]]@(1, 6))
        $hero.WidthPercentage = 100
        $hero.SpacingAfter = 12
        $logoPath = Join-Path $PSScriptRoot 'ProductionPortal_Solb\assets\images\logo.png'
        $logo = [iTextSharp.text.Image]::GetInstance($logoPath)
        $logo.ScaleToFit(80, 54)
        $logoCell = [iTextSharp.text.pdf.PdfPCell]::new($logo)
        $logoCell.Padding = 10
        $logoCell.VerticalAlignment = 5
        $logoCell.HorizontalAlignment = 1
        $hero.AddCell($logoCell) | Out-Null

        $heroText = [iTextSharp.text.pdf.PdfPCell]::new()
        $heroText.BackgroundColor = $maroon
        $heroText.Padding = 12
        $heroText.AddElement([iTextSharp.text.Paragraph]::new('Executive Report - Finished Goods', $white))
        $titleFont = [iTextSharp.text.FontFactory]::GetFont('Helvetica-Bold', [single]19, [iTextSharp.text.BaseColor]::WHITE)
        $heroText.AddElement([iTextSharp.text.Paragraph]::new('Production, Dispatch and Stock', $titleFont))
        $heroText.AddElement([iTextSharp.text.Paragraph]::new("Report date: $reportDay   |   Production day: $productionDay   |   Month: $period", $white))
        $hero.AddCell($heroText) | Out-Null
        $document.Add($hero) | Out-Null

        $table = [iTextSharp.text.pdf.PdfPTable]::new(8)
        $table.WidthPercentage = 100
        $heading = $date.ToString('dd-MMM-yyyy', [Globalization.CultureInfo]::InvariantCulture).ToUpperInvariant()
        Add-Cell $table "Executive Report - Production, Dispatch and Stock - $heading - 7:00am" $bold 8
        foreach ($label in @('Date','Finished Product','Plant','Production (Day-Ton)','Production (Acc.-Month-Ton)','Dispatch (Day-Ton)','Dispatch (Acc.-Month-Ton)','Present Stock (Ton)')) {
            Add-Cell $table $label $white 1 1 $maroon
        }
        Add-Cell $table ($report.ReportDate.ToString('dd.MM.yyyy')) $bold 1 ($report.Rows.Count + 1)
        foreach ($productName in ($report.Rows | Select-Object -ExpandProperty Product -Unique)) {
            $productRows = @($report.Rows | Where-Object Product -eq $productName)
            $first = $true
            foreach ($row in $productRows) {
                if ($first) {
                    Add-Cell $table $row.Product $bold 1 $productRows.Count
                }

                Add-Cell $table $row.Plant $normal
                Add-Cell $table (Format-Tons $(if ($null -eq $row.ProductionDay) { 0 } else { $row.ProductionDay })) $normal
                Add-Cell $table (Format-Tons $(if ($null -eq $row.ProductionMonth) { 0 } else { $row.ProductionMonth })) $normal
                if ($first) {
                    Add-Cell $table (Format-Tons $row.DispatchDay) $normal 1 $productRows.Count
                    Add-Cell $table (Format-Tons $row.DispatchMonth) $normal 1 $productRows.Count
                    Add-Cell $table (Format-Tons $row.PresentStock) $normal 1 $productRows.Count
                    $first = $false
                }
            }
        }
        Add-Cell $table 'Total' $bold 2 1 $gray
        foreach ($amount in $report.TotalProductionDay, $report.TotalProductionMonth, $report.TotalDispatchDay, $report.TotalDispatchMonth, $report.TotalStock) {
            Add-Cell $table (Format-Tons $amount) $bold 1 1 $gray
        }
        $document.Add($table) | Out-Null
        $document.Add([iTextSharp.text.Paragraph]::new("Rebar and Plain Bar dispatch and stock are shared across both mills. Month accumulation uses entered product dispatch.", $normal)) | Out-Null
        if (!$report.HasStockRecord -or !$report.HasDispatchRecord -or $report.UnclassifiedProductionRows -gt 0) {
            $document.Add([iTextSharp.text.Paragraph]::new("Source checks: stock record present: $($report.HasStockRecord), dispatch record present: $($report.HasDispatchRecord), unclassified production rows: $($report.UnclassifiedProductionRows).", $normal)) | Out-Null
        }
    } finally {
        $document.Close()
        $stream.Dispose()
    }

    if ($Preview) { Write-Output $pdf; return }

    $credential = Import-Clixml -LiteralPath (Join-Path $state 'smtp.xml')
    $message = [Net.Mail.MailMessage]::new()
    $message.From = [Net.Mail.MailAddress]::new($credential.UserName)
    $message.To.Add('aarij.mirza@solbsteel.com')
    $message.To.Add('nisar.ahmed@solbsteel.com')
    $smtp = [Net.Mail.SmtpClient]::new('smtp.office365.com', 587)
    try {
        $message.Subject = 'Executive Report - Production, Dispatch and Stock - ' + $date.ToString('dd MMM yyyy')
        if ($TestSend) { $message.Subject = "[TEST] " + $message.Subject }
        $message.Body = "Dear Aarij and Nisar,`r`n`r`nPlease find attached the Executive FG Report for Production, Dispatch and Stock.`r`nReport date: $reportDay`r`nProduction day: $productionDay`r`nMonth: $period`r`n`r`nProduction Portal"
        $message.Attachments.Add([Net.Mail.Attachment]::new($pdf))
        $smtp.EnableSsl = $true
        $smtp.Credentials = $credential.GetNetworkCredential()
        $smtp.Send($message)
        if (!$TestSend) { [IO.File]::WriteAllText($stamp, [DateTime]::UtcNow.ToString('o')) }
        Write-Output "SMTP accepted the report for $($message.To -join ', ')."
    } finally {
        $smtp.Dispose()
        $message.Dispose()
    }
} finally {
    $lock.Dispose()
}

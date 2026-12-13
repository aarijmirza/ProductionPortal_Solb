param([switch]$Preview, [switch]$TestSend)
$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot 'ProductionPortal_Solb\bin'
foreach ($assembly in 'DAL', 'BAL', 'itextsharp') {
    [Reflection.Assembly]::LoadFrom((Join-Path $bin "$assembly.dll")) | Out-Null
}
$riyadh = [TimeZoneInfo]::FindSystemTimeZoneById('Arab Standard Time')
$date = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $riyadh).Date
$state = Join-Path $env:LOCALAPPDATA 'SolbPortal\FGReportMail'
New-Item -ItemType Directory -Path $state -Force | Out-Null
$stamp = Join-Path $state ($date.ToString('yyyyMMdd') + '.sent')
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
    if ($report.Rows.Count -ne 4) { throw 'The report did not return all four plant/product rows.' }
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
        $table = [iTextSharp.text.pdf.PdfPTable]::new(7)
        $table.WidthPercentage = 100
        $heading = $date.ToString('dd-MMM-yyyy', [Globalization.CultureInfo]::InvariantCulture).ToUpperInvariant()
        Add-Cell $table "Executive Report - Production, Dispatch and Stock - $heading - 7:00am" $bold 7
        foreach ($label in @('Plant','FG','Production (Day-Ton)','Production (Acc.-Month-Ton)','Dispatch (Day-Ton)','Dispatch (Acc.-Month-Ton)','Present Stock (Ton)')) {
            Add-Cell $table $label $white 1 1 $maroon
        }
        foreach ($row in $report.Rows) {
            if ($row.Product -ne 'Wire Rod') {
                $plantRows = if ($row.Plant -eq 'RM2') { 2 } else { 1 }
                Add-Cell $table $row.Plant $bold 1 $plantRows
            }
            Add-Cell $table $row.Product $normal
            $productionDay = if ($null -eq $row.ProductionDay) { 0 } else { $row.ProductionDay }
            $productionMonth = if ($null -eq $row.ProductionMonth) { 0 } else { $row.ProductionMonth }
            Add-Cell $table (Format-Tons $productionDay) $normal
            Add-Cell $table (Format-Tons $productionMonth) $normal
            if ($row.Plant -eq 'RM1') {
                Add-Cell $table (Format-Tons $report.SharedRebarDispatchDay) $normal 1 2
                Add-Cell $table '-' $normal 1 2
                Add-Cell $table (Format-Tons $report.SharedRebarStock) $normal 1 2
            } elseif ($row.Product -ne 'Rebar') {
                Add-Cell $table (Format-Tons $row.DispatchDay) $normal
                Add-Cell $table (Format-Tons $row.DispatchMonth) $normal
                Add-Cell $table (Format-Tons $row.PresentStock) $normal
            }
        }
        Add-Cell $table 'Total' $bold 2 1 $gray
        foreach ($amount in $report.TotalProductionDay, $report.TotalProductionMonth, $report.TotalDispatchDay, $report.TotalDispatchMonth, $report.TotalStock) {
            Add-Cell $table (Format-Tons $amount) $bold 1 1 $gray
        }
        $document.Add($table) | Out-Null
        $document.Add([iTextSharp.text.Paragraph]::new("Rebar dispatch and stock are shared across both rolling mills. Month-to-date dispatch is recorded as a total.", $normal)) | Out-Null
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
        $message.Body = "Dear Aarij and Nisar,`r`n`r`nPlease find attached today's Executive Report for Production, Dispatch and Stock.`r`n`r`nProduction Portal"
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

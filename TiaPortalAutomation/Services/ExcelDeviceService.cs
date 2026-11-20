using ClosedXML.Excel;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Xml;
using TiaPortalAutomation.Models;

namespace TiaPortalAutomation.Services
{
    public class ExcelDeviceService
    {
        private const string DefaultSheetName = "Devices";

        /// <summary>
        /// Hazır örnek Excel şablonu oluşturur.
        /// </summary>
        public void CreateSampleTemplate(string filePath)
        {
            using (var workbook = new XLWorkbook())
            {
                var ws = workbook.Worksheets.Add(DefaultSheetName);

                ws.Cell(1, 1).Value = "DeviceName";
                ws.Cell(1, 2).Value = "OrderNumber";
                ws.Cell(1, 3).Value = "Version";
                ws.Cell(1, 4).Value = "SubnetName";
                ws.Cell(1, 5).Value = "IpAddress";

                var headerRange = ws.Range(1, 1, 1, 5);
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E78");
                headerRange.Style.Font.FontColor = XLColor.White;

                // Örnek satırlar (Kendi donanım sipariş kodlarına göre güncelleyebilirsin)
                ws.Cell(2, 1).Value = "PLC_Hat1";
                ws.Cell(2, 2).Value = "6ES7 511-1AK02-0AB0";
                ws.Cell(2, 3).Value = "V2.9";
                ws.Cell(2, 4).Value = "PN_Network_1";
                ws.Cell(2, 5).Value = "192.168.0.10";

                ws.Columns().AdjustToContents();
                workbook.SaveAs(filePath);
            }
        }

        /// <summary>
        /// Excel dosyasındaki Devices sayfasını (veya ilk sayfayı) okuyarak cihaz listesi döndürür.
        /// </summary>
        public List<DeviceRowModel> ReadDevicesFromExcel(string excelPath)
        {
            if (!File.Exists(excelPath))
                throw new FileNotFoundException("Excel dosyası bulunamadı.", excelPath);

            var result = new List<DeviceRowModel>();

            using (var workbook = new XLWorkbook(excelPath))
            {
                IXLWorksheet ws = workbook.Worksheets.Contains(DefaultSheetName)
                    ? workbook.Worksheet(DefaultSheetName)
                    : workbook.Worksheets.First();

                int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
                int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;

                if (lastRow < 2 || lastCol < 2)
                    return result;

                // Başlık satırını bul (ilk 10 satır içinde)
                int headerRow = FindHeaderRow(ws, Math.Min(lastRow, 10), lastCol);
                var colMap = BuildColumnMap(ws, headerRow, lastCol);

                for (int r = headerRow + 1; r <= lastRow; r++)
                {
                    var row = new DeviceRowModel
                    {
                        DeviceName = GetCellText(ws, r, colMap, "devicename", "cihazadi", "name"),
                        OrderNumber = GetCellText(ws, r, colMap, "ordernumber", "sipariskodu", "mlfb"),
                        Version = GetCellText(ws, r, colMap, "version", "surum", "firmware"),
                        SubnetName = GetCellText(ws, r, colMap, "subnetname", "subnet", "network", "ag"),
                        IpAddress = GetCellText(ws, r, colMap, "ipaddress", "ip", "ipadresi")
                    };

                    if (row.IsEmptyRow)
                        continue;

                    if (string.IsNullOrWhiteSpace(row.DeviceName))
                        throw new InvalidOperationException($"Satır {r}: 'DeviceName' alanı boş olamaz.");

                    if (string.IsNullOrWhiteSpace(row.OrderNumber))
                        throw new InvalidOperationException($"Satır {r} ({row.DeviceName}): 'OrderNumber' alanı boş olamaz.");

                    result.Add(row);
                }
            }

            return result;
        }

        /// <summary>
        /// Mevcut Excel listesi ile daha önce işlenmiş snapshot'ı karşılaştırır.
        /// </summary>
        public List<DeviceDiffItem> CalculateDiff(
    List<DeviceRowModel> currentExcelRows,
    List<DeviceRowModel> previousSnapshotRows,
    Func<DeviceRowModel, bool> existsInProjectPredicate = null)
        {
            var diffs = new List<DeviceDiffItem>();
            var prevByName = (previousSnapshotRows ?? new List<DeviceRowModel>())
                .GroupBy(x => x.DeviceName.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var current in currentExcelRows)
            {
                string key = current.DeviceName.Trim();
                seenKeys.Add(key);

                bool existsInProject = existsInProjectPredicate == null || existsInProjectPredicate(current);

                if (!existsInProject)
                {
                    // Hem hiç eklenmemiş olabilir hem de TIA Portal'dan elle silinmiş olabilir -> yeniden eklenmeli
                    diffs.Add(new DeviceDiffItem
                    {
                        Status = DeviceDiffStatus.Added,
                        CurrentRow = current,
                        PreviousRow = prevByName.TryGetValue(key, out var p) ? p : null
                    });
                }
                else if (!prevByName.TryGetValue(key, out var prev))
                {
                    diffs.Add(new DeviceDiffItem
                    {
                        Status = DeviceDiffStatus.Added,
                        CurrentRow = current
                    });
                }
                else if (!string.Equals(prev.Fingerprint, current.Fingerprint, StringComparison.Ordinal))
                {
                    diffs.Add(new DeviceDiffItem
                    {
                        Status = DeviceDiffStatus.Modified,
                        CurrentRow = current,
                        PreviousRow = prev
                    });
                }
                else
                {
                    diffs.Add(new DeviceDiffItem
                    {
                        Status = DeviceDiffStatus.Unchanged,
                        CurrentRow = current,
                        PreviousRow = prev
                    });
                }
            }

            foreach (var prev in previousSnapshotRows ?? new List<DeviceRowModel>())
            {
                if (!seenKeys.Contains(prev.DeviceName.Trim()))
                {
                    diffs.Add(new DeviceDiffItem
                    {
                        Status = DeviceDiffStatus.Removed,
                        PreviousRow = prev
                    });
                }
            }

            return diffs;
        }

        public string GetSnapshotFilePath(string projectPathOrName, string excelPath = null)
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TiaPortalAutomation",
                "Snapshots");

            Directory.CreateDirectory(appDataDir);

            string safeKey = SanitizeFileName($"{projectPathOrName}_{DefaultSheetName}");
            return Path.Combine(appDataDir, $"{safeKey}.json");
        }

        public List<DeviceRowModel> LoadSnapshot(string snapshotPath)
        {
            if (!File.Exists(snapshotPath))
                return new List<DeviceRowModel>();

            string json = File.ReadAllText(snapshotPath);
            return JsonConvert.DeserializeObject<List<DeviceRowModel>>(json) ?? new List<DeviceRowModel>();
        }

        public void SaveSnapshot(string snapshotPath, List<DeviceRowModel> rows)
        {
            string json = JsonConvert.SerializeObject(
                rows ?? new List<DeviceRowModel>(),
                Newtonsoft.Json.Formatting.Indented);
            File.WriteAllText(snapshotPath, json);
        }

        private static int FindHeaderRow(IXLWorksheet ws, int maxSearchRow, int lastCol)
        {
            for (int r = 1; r <= maxSearchRow; r++)
            {
                for (int c = 1; c <= lastCol; c++)
                {
                    string norm = NormalizeHeader(ws.Cell(r, c).GetString());
                    if (norm == "devicename" || norm == "cihazadi" || norm == "ordernumber" || norm == "sipariskodu")
                        return r;
                }
            }
            return 1;
        }

        private static Dictionary<string, int> BuildColumnMap(IXLWorksheet ws, int headerRow, int lastCol)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 1; c <= lastCol; c++)
            {
                string norm = NormalizeHeader(ws.Cell(headerRow, c).GetString());
                if (!string.IsNullOrEmpty(norm) && !map.ContainsKey(norm))
                {
                    map[norm] = c;
                }
            }
            return map;
        }

        private static string GetCellText(IXLWorksheet ws, int row, Dictionary<string, int> colMap, params string[] candidates)
        {
            foreach (var cand in candidates)
            {
                if (colMap.TryGetValue(cand, out int colIdx))
                {
                    return ws.Cell(row, colIdx).GetString().Trim();
                }
            }
            return string.Empty;
        }

        private static string NormalizeHeader(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            return new string(raw.Trim().ToLowerInvariant()
                .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u')
                .Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c')
                .Where(char.IsLetterOrDigit).ToArray());
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name;
        }
    }
}
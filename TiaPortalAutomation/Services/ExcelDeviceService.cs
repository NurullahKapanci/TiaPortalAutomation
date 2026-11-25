using ClosedXML.Excel;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("Geçerli bir dosya yolu belirtilmelidir.", nameof(filePath));

            using (var wb = new XLWorkbook())
            {
                // 1. Devices Sayfası
                var wsDevices = wb.Worksheets.Add("Devices");
                string[] deviceHeaders = { "DeviceName", "OrderNumber", "Version", "SubnetName", "IpAddress", "SubnetMask", "Comment" };
                WriteHeaderRow(wsDevices, deviceHeaders);

                wsDevices.Cell(2, 1).Value = "PLC_Hat1";
                wsDevices.Cell(2, 2).Value = "6ES7 511-1AK02-0AB0";
                wsDevices.Cell(2, 3).Value = "V2.9";
                wsDevices.Cell(2, 4).Value = "PN_Network_1";
                wsDevices.Cell(2, 5).Value = "192.168.0.10";
                wsDevices.Cell(2, 6).Value = "255.255.255.0";
                wsDevices.Cell(2, 7).Value = "Ana hat kontrol CPU";
                wsDevices.Columns().AdjustToContents();

                // 2. PlcDataTypes Sayfası (PlcTags sayfasından önce)
                var wsUdt = wb.Worksheets.Add("PlcDataTypes");
                string[] udtHeaders = { "PlcDeviceName", "FolderPath", "UdtName", "MemberName", "DataType", "StartValue", "Comment" };
                WriteHeaderRow(wsUdt, udtHeaders);

                wsUdt.Cell(2, 1).Value = "PLC_Hat1";
                wsUdt.Cell(2, 2).Value = "Hat1/Konveyor";
                wsUdt.Cell(2, 3).Value = "UDT_Motor";
                wsUdt.Cell(2, 4).Value = "RunCmd";
                wsUdt.Cell(2, 5).Value = "Bool";
                wsUdt.Cell(2, 6).Value = "false";
                wsUdt.Cell(2, 7).Value = "Motor calistirma komutu";

                wsUdt.Cell(3, 1).Value = "PLC_Hat1";
                wsUdt.Cell(3, 2).Value = "Hat1/Konveyor";
                wsUdt.Cell(3, 3).Value = "UDT_Motor";
                wsUdt.Cell(3, 4).Value = "IsRunning";
                wsUdt.Cell(3, 5).Value = "Bool";
                wsUdt.Cell(3, 6).Value = "false";
                wsUdt.Cell(3, 7).Value = "Motor calisiyor bilgisi";

                wsUdt.Cell(4, 1).Value = "PLC_Hat1";
                wsUdt.Cell(4, 2).Value = "Hat1/Konveyor";
                wsUdt.Cell(4, 3).Value = "UDT_Motor";
                wsUdt.Cell(4, 4).Value = "TargetSpeed";
                wsUdt.Cell(4, 5).Value = "Real";
                wsUdt.Cell(4, 6).Value = "0.0";
                wsUdt.Cell(4, 7).Value = "Hedef hiz (rpm)";

                wsUdt.Cell(5, 1).Value = "PLC_Hat1";
                wsUdt.Cell(5, 2).Value = "";
                wsUdt.Cell(5, 3).Value = "UDT_Alarm";
                wsUdt.Cell(5, 4).Value = "Ack";
                wsUdt.Cell(5, 5).Value = "Bool";
                wsUdt.Cell(5, 6).Value = "false";
                wsUdt.Cell(5, 7).Value = "Genel alarm onay";
                wsUdt.Columns().AdjustToContents();

                // 3. PlcTags Sayfası
                var wsTags = wb.Worksheets.Add("PlcTags");
                string[] tagHeaders = { "PlcDeviceName", "FolderPath", "TagTableName", "TagName", "DataType", "LogicalAddress", "Comment" };
                WriteHeaderRow(wsTags, tagHeaders);

                wsTags.Cell(2, 1).Value = "PLC_Hat1";
                wsTags.Cell(2, 2).Value = ""; // Boş bırakılırsa kök 'PLC tags' altında açılır
                wsTags.Cell(2, 3).Value = "Default tag table";
                wsTags.Cell(2, 4).Value = "Start_Button";
                wsTags.Cell(2, 5).Value = "Bool";
                wsTags.Cell(2, 6).Value = "%I0.0";
                wsTags.Cell(2, 7).Value = "Hat başlatma butonu";

                wsTags.Cell(3, 1).Value = "PLC_Hat1";
                wsTags.Cell(3, 2).Value = "";
                wsTags.Cell(3, 3).Value = "Default tag table";
                wsTags.Cell(3, 4).Value = "Motor_Run";
                wsTags.Cell(3, 5).Value = "Bool";
                wsTags.Cell(3, 6).Value = "%Q0.0";
                wsTags.Cell(3, 7).Value = "Ana motor çıkışı";

                wsTags.Cell(4, 1).Value = "PLC_Hat1";
                wsTags.Cell(4, 2).Value = "Hat1/Konveyor";
                wsTags.Cell(4, 3).Value = "Konveyor_Tags";
                wsTags.Cell(4, 4).Value = "Line_Speed";
                wsTags.Cell(4, 5).Value = "Real";
                wsTags.Cell(4, 6).Value = "%MD20";
                wsTags.Cell(4, 7).Value = "Hat hızı (m/dk)";
                wsTags.Columns().AdjustToContents();

                // 4. DataBlocks Sayfası
                var wsDb = wb.Worksheets.Add("DataBlocks");
                string[] dbHeaders = { "PlcDeviceName", "FolderPath", "BlockName", "FieldName", "DataType", "InitialValue", "Comment" };
                WriteHeaderRow(wsDb, dbHeaders);

                wsDb.Cell(2, 1).Value = "PLC_Hat1";
                wsDb.Cell(2, 2).Value = "Hat1/Konveyor";
                wsDb.Cell(2, 3).Value = "DB_Process";
                wsDb.Cell(2, 4).Value = "TargetSpeed";
                wsDb.Cell(2, 5).Value = "Real";
                wsDb.Cell(2, 6).Value = "0.0";
                wsDb.Cell(2, 7).Value = "Hedef hız değeri";

                wsDb.Cell(3, 1).Value = "PLC_Hat1";
                wsDb.Cell(3, 2).Value = "Hat1/Konveyor";
                wsDb.Cell(3, 3).Value = "DB_Process";
                wsDb.Cell(3, 4).Value = "BatchCount";
                wsDb.Cell(3, 5).Value = "Int";
                wsDb.Cell(3, 6).Value = "0";
                wsDb.Cell(3, 7).Value = "Üretim parti sayacı";
                wsDb.Columns().AdjustToContents();

                string directory = System.IO.Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                wb.SaveAs(filePath);
            }
        }

        private static void WriteHeaderRow(IXLWorksheet ws, string[] headers)
        {
            for (int col = 1; col <= headers.Length; col++)
            {
                ws.Cell(1, col).Value = headers[col - 1];
            }

            var headerRange = ws.Range(1, 1, 1, headers.Length);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E78");
            headerRange.Style.Font.FontColor = XLColor.White;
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
                    string subnetMask = NormalizeSubnetMask(GetCellText(ws, r, colMap, "subnetmask", "mask", "altmaske"));
                    if (string.IsNullOrWhiteSpace(subnetMask))
                    {
                        subnetMask = "255.255.255.0";
                    }

                    string comment = GetCellText(ws, r, colMap, "comment", "aciklama", "yorum", "note");

                    var row = new DeviceRowModel
                    {
                        DeviceName = GetCellText(ws, r, colMap, "devicename", "cihazadi", "name"),
                        OrderNumber = GetCellText(ws, r, colMap, "ordernumber", "sipariskodu", "mlfb"),
                        Version = GetCellText(ws, r, colMap, "version", "surum", "firmware"),
                        SubnetName = GetCellText(ws, r, colMap, "subnetname", "subnet", "network", "ag"),
                        IpAddress = GetCellText(ws, r, colMap, "ipaddress", "ip", "ipadresi"),
                        SubnetMask = subnetMask,
                        Comment = comment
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

        private static string NormalizeSubnetMask(string rawMask)
        {
            if (string.IsNullOrWhiteSpace(rawMask))
                return "255.255.255.0";

            string cleaned = rawMask.Trim();

            // Zaten 4 oktetli (noktalı) formattaysa doğrudan döndür
            if (System.Net.IPAddress.TryParse(cleaned, out _) && cleaned.Split('.').Length == 4)
                return cleaned;

            // Binlik ayraç (virgül/boşluk) varsa temizle; 12 haneli sayıysa 3'er haneli 4 oktete böl
            string digitsOnly = new string(cleaned.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 12)
            {
                string formatted = string.Join(".",
                    digitsOnly.Substring(0, 3),
                    digitsOnly.Substring(3, 3),
                    digitsOnly.Substring(6, 3),
                    digitsOnly.Substring(9, 3));

                if (System.Net.IPAddress.TryParse(formatted, out _))
                    return formatted;
            }

            return cleaned;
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
            string appDataDir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TiaPortalAutomation",
                "Snapshots");

            Directory.CreateDirectory(appDataDir);

            string safeKey = SanitizeFileName($"{projectPathOrName}_{DefaultSheetName}");
            return System.IO.Path.Combine(appDataDir, $"{safeKey}.json");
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
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name;
        }

        public List<PlcTagRowModel> ReadPlcTagsFromExcel(string filePath)
        {
            var result = new List<PlcTagRowModel>();
            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
                return result;

            using (var wb = new XLWorkbook(filePath))
            {
                var ws = wb.Worksheets.FirstOrDefault(w =>
                    string.Equals(w.Name.Trim(), "PlcTags", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(w.Name.Trim(), "Tags", StringComparison.OrdinalIgnoreCase));
                if (ws == null)
                    return result;

                var range = ws.RangeUsed();
                if (range == null)
                    return result;

                int firstRow = range.FirstRow().RowNumber();
                int lastRow = range.LastRow().RowNumber();

                int colPlc = FindCol(ws, firstRow, "PlcDeviceName", "DeviceName", "PLC");
                int colFolder = FindCol(ws, firstRow, "FolderPath", "Folder", "KlasorYolu", "KlasörYolu", "Klasor", "Klasör");
                int colTable = FindCol(ws, firstRow, "TagTableName", "TableName", "TagTable");
                int colTag = FindCol(ws, firstRow, "TagName", "Name");
                int colType = FindCol(ws, firstRow, "DataType", "Type");
                int colAddr = FindCol(ws, firstRow, "LogicalAddress", "Address");
                int colComment = FindCol(ws, firstRow, "Comment", "Description");

                for (int r = firstRow + 1; r <= lastRow; r++)
                {
                    string plcName = CellStr(ws, r, colPlc);
                    string tagName = CellStr(ws, r, colTag);
                    string logicalAddr = CellStr(ws, r, colAddr);

                    if (string.IsNullOrWhiteSpace(plcName) &&
                        string.IsNullOrWhiteSpace(tagName) &&
                        string.IsNullOrWhiteSpace(logicalAddr))
                    {
                        continue;
                    }

                    string folderPath = NormalizeFolderPath(CellStr(ws, r, colFolder));
                    string tableName = CellStr(ws, r, colTable);
                    string dataType = CellStr(ws, r, colType);
                    string comment = CellStr(ws, r, colComment);

                    result.Add(new PlcTagRowModel
                    {
                        PlcDeviceName = plcName,
                        FolderPath = folderPath,
                        TagTableName = string.IsNullOrWhiteSpace(tableName) ? "Default tag table" : tableName,
                        TagName = tagName,
                        DataType = string.IsNullOrWhiteSpace(dataType) ? "Bool" : dataType,
                        LogicalAddress = logicalAddr,
                        Comment = comment
                    });
                }
            }

            return result;
        }

        public List<DataBlockFieldModel> ReadDataBlockFieldsFromExcel(string filePath)
        {
            var result = new List<DataBlockFieldModel>();
            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
                return result;

            using (var wb = new XLWorkbook(filePath))
            {
                var ws = wb.Worksheets.FirstOrDefault(w =>
                    string.Equals(w.Name.Trim(), "DataBlocks", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(w.Name.Trim(), "DB", StringComparison.OrdinalIgnoreCase));
                if (ws == null)
                    return result;

                var range = ws.RangeUsed();
                if (range == null)
                    return result;

                int firstRow = range.FirstRow().RowNumber();
                int lastRow = range.LastRow().RowNumber();

                int colPlc = FindCol(ws, firstRow, "PlcDeviceName", "DeviceName", "PLC");
                int colFolder = FindCol(ws, firstRow, "FolderPath", "Folder", "KlasorYolu", "KlasörYolu", "Klasor", "Klasör");
                int colBlock = FindCol(ws, firstRow, "BlockName", "DbName", "Block");
                int colField = FindCol(ws, firstRow, "FieldName", "Name", "Variable");
                int colType = FindCol(ws, firstRow, "DataType", "Type");
                int colInit = FindCol(ws, firstRow, "InitialValue", "StartValue");
                int colComment = FindCol(ws, firstRow, "Comment", "Description");

                for (int r = firstRow + 1; r <= lastRow; r++)
                {
                    string plcName = CellStr(ws, r, colPlc);
                    string blockName = CellStr(ws, r, colBlock);
                    string fieldName = CellStr(ws, r, colField);

                    if (string.IsNullOrWhiteSpace(plcName) &&
                        string.IsNullOrWhiteSpace(blockName) &&
                        string.IsNullOrWhiteSpace(fieldName))
                    {
                        continue;
                    }

                    string folderPath = NormalizeFolderPath(CellStr(ws, r, colFolder));
                    string dataType = CellStr(ws, r, colType);
                    string initVal = CellStr(ws, r, colInit);
                    string comment = CellStr(ws, r, colComment);

                    result.Add(new DataBlockFieldModel
                    {
                        PlcDeviceName = plcName,
                        FolderPath = folderPath,
                        BlockName = string.IsNullOrWhiteSpace(blockName) ? "DB_Process" : blockName,
                        FieldName = fieldName,
                        DataType = string.IsNullOrWhiteSpace(dataType) ? "Real" : dataType,
                        InitialValue = initVal,
                        Comment = comment
                    });
                }
            }

            return result;
        }

        private static int FindCol(IXLWorksheet ws, int headerRow, params string[] names)
        {
            int lastCol = ws.LastColumnUsed() != null ? ws.LastColumnUsed().ColumnNumber() : 0;
            for (int c = 1; c <= lastCol; c++)
            {
                string header = ws.Cell(headerRow, c).GetString().Trim();
                foreach (string n in names)
                {
                    if (string.Equals(header, n, StringComparison.OrdinalIgnoreCase))
                        return c;
                }
            }
            return -1;
        }

        private static string CellStr(IXLWorksheet ws, int row, int col)
        {
            return col > 0 ? ws.Cell(row, col).GetString().Trim() : string.Empty;
        }

        public static string NormalizeFolderPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
                return string.Empty;

            var parts = rawPath
                .Replace('\\', '/')
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrWhiteSpace(p));

            return string.Join("/", parts);
        }

        public List<PlcDataTypeMemberModel> ReadPlcDataTypesFromExcel(string filePath)
        {
            var result = new List<PlcDataTypeMemberModel>();
            if (string.IsNullOrWhiteSpace(filePath))
                return result;

            using (var workbook = new XLWorkbook(filePath))
            {
                var worksheet = workbook.Worksheets.FirstOrDefault(ws =>
                    string.Equals(ws.Name, "PlcDataTypes", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ws.Name, "PlcDataType", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ws.Name, "UDT", StringComparison.OrdinalIgnoreCase));

                if (worksheet == null)
                    return result;

                var headerMap = BuildHeaderMap(worksheet);
                var lastRowUsed = worksheet.LastRowUsed();
                int lastRow = lastRowUsed != null ? lastRowUsed.RowNumber() : 1;

                for (int row = 2; row <= lastRow; row++)
                {
                    string deviceName = GetCellString(worksheet, row, headerMap, "PlcDeviceName", "DeviceName", "Plc");
                    string folderPath = NormalizeFolderPath(GetCellString(worksheet, row, headerMap,
                        "FolderPath", "Folder", "KlasorYolu", "KlasörYolu", "Klasor", "Klasör"));
                    string udtName = GetCellString(worksheet, row, headerMap, "UdtName", "DataTypeName", "Udt", "TypeName");
                    string memberName = GetCellString(worksheet, row, headerMap, "MemberName", "FieldName", "ElementName", "Name");
                    string dataType = GetCellString(worksheet, row, headerMap, "DataType", "Type", "VarType");
                    string startValue = GetCellString(worksheet, row, headerMap, "StartValue", "InitialValue", "DefaultValue", "Value");
                    string comment = GetCellString(worksheet, row, headerMap, "Comment", "Description", "Açıklama");

                    bool allEmpty = string.IsNullOrWhiteSpace(deviceName) &&
                                    string.IsNullOrWhiteSpace(folderPath) &&
                                    string.IsNullOrWhiteSpace(udtName) &&
                                    string.IsNullOrWhiteSpace(memberName) &&
                                    string.IsNullOrWhiteSpace(dataType) &&
                                    string.IsNullOrWhiteSpace(startValue) &&
                                    string.IsNullOrWhiteSpace(comment);

                    if (allEmpty)
                        continue;

                    var item = new PlcDataTypeMemberModel
                    {
                        PlcDeviceName = deviceName.Trim(),
                        FolderPath = folderPath,
                        UdtName = udtName.Trim(),
                        MemberName = memberName.Trim(),
                        DataType = string.IsNullOrWhiteSpace(dataType) ? "Bool" : dataType.Trim(),
                        StartValue = startValue.Trim(),
                        Comment = comment.Trim()
                    };

                    if (string.IsNullOrWhiteSpace(item.PlcDeviceName) ||
                        string.IsNullOrWhiteSpace(item.UdtName) ||
                        string.IsNullOrWhiteSpace(item.MemberName))
                    {
                        item.StatusText = "Eksik Satır";
                    }

                    result.Add(item);
                }
            }

            return result;
        }

        private static Dictionary<string, int> BuildHeaderMap(IXLWorksheet worksheet)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var lastColUsed = worksheet.LastColumnUsed();
            int lastCol = lastColUsed != null ? lastColUsed.ColumnNumber() : 1;

            for (int col = 1; col <= lastCol; col++)
            {
                string header = worksheet.Cell(1, col).GetString().Trim();
                if (!string.IsNullOrWhiteSpace(header) && !map.ContainsKey(header))
                {
                    map[header] = col;
                }
            }

            return map;
        }

        private static string GetCellString(
            IXLWorksheet worksheet,
            int row,
            Dictionary<string, int> headerMap,
            params string[] candidateHeaders)
        {
            foreach (var candidate in candidateHeaders)
            {
                int colIndex;
                if (headerMap.TryGetValue(candidate, out colIndex))
                {
                    return worksheet.Cell(row, colIndex).GetString();
                }
            }

            return string.Empty;
        }

    }
}
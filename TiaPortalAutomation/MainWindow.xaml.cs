using ClosedXML.Excel;
using Microsoft.Win32;
using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using TiaPortalAutomation.Models;
using TiaPortalAutomation.Services;

namespace TiaPortalAutomation
{
    public partial class MainWindow : Window
    {
        private readonly TiaPortalService _tiaService;
        private readonly ExcelDeviceService _excelService;
        private List<DeviceRowModel> _currentExcelRows = new List<DeviceRowModel>();
        private List<DeviceDiffItem> _currentDiffs = new List<DeviceDiffItem>();
        private List<PlcTagRowModel> _currentPlcTags = new List<PlcTagRowModel>();
        private List<DataBlockFieldModel> _currentDbFields = new List<DataBlockFieldModel>();
        private string _currentSnapshotPath;
        public ObservableCollection<PlcDataTypeMemberModel> PlcDataTypes { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            _tiaService = new TiaPortalService();
            _excelService = new ExcelDeviceService();
        }

        private void BtnBrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            // Ekstra NuGet paketi gerektirmeden klasör seçimi için SaveFileDialog hilesi
            var dialog = new SaveFileDialog
            {
                Title = "Projenin oluşturulacağı klasörü seçin",
                Filter = "Klasör|*.this_is_a_folder",
                FileName = "KlasorSec",
                InitialDirectory = Directory.Exists(TxtTargetFolder.Text) ? TxtTargetFolder.Text : @"C:\"
            };

            if (dialog.ShowDialog() == true)
            {
                string selectedDir = Path.GetDirectoryName(dialog.FileName);
                if (!string.IsNullOrEmpty(selectedDir))
                {
                    TxtTargetFolder.Text = selectedDir;
                }
            }
        }

        private void BtnBrowseProject_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Title = "TIA Portal V21 Projesi Seçin",
                Filter = "TIA Portal V21 Projesi (*.ap21)|*.ap21|Tüm Dosyalar (*.*)|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                TxtExistingProjectPath.Text = openFileDialog.FileName;
            }
        }

        private async void BtnCreateProject_Click(object sender, RoutedEventArgs e)
        {
            string projectName = TxtNewProjectName.Text.Trim();
            string targetFolder = TxtTargetFolder.Text.Trim();

            if (string.IsNullOrWhiteSpace(projectName) || string.IsNullOrWhiteSpace(targetFolder))
            {
                MessageBox.Show("Lütfen proje adı ve hedef klasör yolunu girin.", "Eksik Bilgi", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetLoadingState(true, $"TIA Portal başlatılıyor ve '{projectName}' oluşturuluyor...");

            try
            {
                bool withUi = ChkWithUi.IsChecked == true;
                await _tiaService.CreateNewProjectAsync(targetFolder, projectName, withUi);

                SwitchToWorkspaceView();
                SetLoadingState(false, $"Proje oluşturuldu: {_tiaService.CurrentProject.Name}");
            }
            catch (Exception ex)
            {
                SetLoadingState(false, "Hata oluştu.");
                MessageBox.Show($"Proje oluşturulurken hata oluştu:\n\n{ex.Message}", "TIA Openness Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnOpenProject_Click(object sender, RoutedEventArgs e)
        {
            string projectPath = TxtExistingProjectPath.Text.Trim();

            if (string.IsNullOrWhiteSpace(projectPath) || !File.Exists(projectPath))
            {
                MessageBox.Show("Lütfen geçerli bir .ap21 proje dosyası seçin.", "Dosya Seçilmedi", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetLoadingState(true, "TIA Portal başlatılıyor ve mevcut proje açılıyor...");

            try
            {
                bool withUi = ChkWithUi.IsChecked == true;
                await _tiaService.OpenExistingProjectAsync(projectPath, withUi);

                SwitchToWorkspaceView();
                SetLoadingState(false, $"Proje açıldı: {_tiaService.CurrentProject.Name}");
            }
            catch (Exception ex)
            {
                SetLoadingState(false, "Hata oluştu.");
                MessageBox.Show($"Proje açılırken hata oluştu:\n\n{ex.Message}", "TIA Openness Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCloseProject_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _tiaService.CloseCurrentProject();
                WorkspaceView.Visibility = Visibility.Collapsed;
                ProjectSelectionView.Visibility = Visibility.Visible;
                TxtStatus.Text = "Proje kapatıldı. Yeni işlem seçebilirsiniz.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Proje kapatılırken hata: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SwitchToWorkspaceView()
        {
            if (_tiaService.CurrentProject == null) return;

            TxtActiveProjectTitle.Text = $"Aktif Proje: {_tiaService.CurrentProject.Name}";
            TxtActiveProjectPath.Text = $"Konum: {_tiaService.CurrentProject.Path.FullName}";

            ProjectSelectionView.Visibility = Visibility.Collapsed;
            WorkspaceView.Visibility = Visibility.Visible;
        }

        private void SetLoadingState(bool isLoading, string statusMessage)
        {
            TxtStatus.Text = statusMessage;
            ProgressLoading.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;

            BtnCreateProject.IsEnabled = !isLoading;
            BtnOpenProject.IsEnabled = !isLoading;
            BtnBrowseFolder.IsEnabled = !isLoading;
            BtnBrowseProject.IsEnabled = !isLoading;
            ChkWithUi.IsEnabled = !isLoading;
            BtnBrowseExcel.IsEnabled = !isLoading;
            BtnCreateTemplate.IsEnabled = !isLoading;
            BtnAnalyzeExcel.IsEnabled = !isLoading;
            BtnCloseProject.IsEnabled = !isLoading;
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _tiaService?.Dispose();
        }

        private void BtnBrowseExcel_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Cihaz Listesi Excel Dosyası Seçin",
                Filter = "Excel Dosyası (*.xlsx)|*.xlsx|Tüm Dosyalar (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                TxtExcelPath.Text = dlg.FileName;
                GridDiffs.ItemsSource = null;
                BtnApplyChanges.IsEnabled = false;
                RemovedWarningPanel.Visibility = Visibility.Collapsed;
                ChkDeleteRemovedDevices.IsChecked = false;
                TxtStatus.Text = "Excel seçildi. Değişiklikleri Analiz Et butonuna tıklayın.";
            }
        }

        private void BtnCreateTemplate_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = "Örnek Devices Excel Şablonunu Kaydet",
                Filter = "Excel Dosyası (*.xlsx)|*.xlsx",
                FileName = "TiaDevices_Template.xlsx"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    _excelService.CreateSampleTemplate(dlg.FileName);
                    TxtExcelPath.Text = dlg.FileName;
                    MessageBox.Show($"Örnek şablon oluşturuldu:\n{dlg.FileName}", "Şablon Hazır", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Şablon oluşturulurken hata:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnAnalyzeExcel_Click(object sender, RoutedEventArgs e)
        {
            string excelPath = TxtExcelPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(excelPath) || !System.IO.File.Exists(excelPath))
            {
                MessageBox.Show("Lütfen geçerli bir .xlsx dosyası seçin.", "Dosya Gerekli", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_tiaService.CurrentProject == null)
            {
                MessageBox.Show("Önce açık bir TIA Portal projesi bulunmalıdır.", "Proje Yok", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _currentExcelRows = _excelService.ReadDevicesFromExcel(excelPath);

                string projectKey = _tiaService.CurrentProject.Path != null
                    ? _tiaService.CurrentProject.Path.FullName
                    : _tiaService.CurrentProject.Name;

                _currentSnapshotPath = _excelService.GetSnapshotFilePath(projectKey, excelPath);
                var previousRows = _excelService.LoadSnapshot(_currentSnapshotPath);

                _currentDiffs = _excelService.CalculateDiff(
                    _currentExcelRows,
                    previousRows,
                    row => _tiaService.DeviceExistsInProject(row));
                GridDiffs.ItemsSource = _currentDiffs;

                // Mevcut proje cihazlarını sözlüğe topla
                var projectDevicesByName = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);

                if (_tiaService.CurrentProject != null && _tiaService.CurrentProject.Devices != null)
                {
                    foreach (Device dev in _tiaService.CurrentProject.Devices)
                    {
                        if (dev != null && !string.IsNullOrWhiteSpace(dev.Name) && !projectDevicesByName.ContainsKey(dev.Name))
                        {
                            projectDevicesByName[dev.Name] = dev;
                        }
                    }
                }

                // PLC Data Types, PLC Tags ve Data Blocks sayfalarını oku, durumlarını hesapla ve tablolara bağla
                InitializePlcDataTypesCollection();
                PlcDataTypes.Clear();

                List<PlcDataTypeMemberModel> loadedUdts = _excelService.ReadPlcDataTypesFromExcel(excelPath);
                if (loadedUdts != null)
                {
                    for (int i = 0; i < loadedUdts.Count; i++)
                    {
                        PlcDataTypes.Add(loadedUdts[i]);
                    }
                }

                foreach (IGrouping<string, PlcDataTypeMemberModel> grp in PlcDataTypes
                    .Where(r => r != null)
                    .GroupBy(r => (r.PlcDeviceName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase))
                {
                    Device targetDevice = ResolveTargetDevice(projectDevicesByName, grp.Key);
                    _tiaService.EvaluatePlcDataTypeRowsStatus(targetDevice, grp);
                }

                if (GridPlcDataTypes != null)
                {
                    GridPlcDataTypes.ItemsSource = null;
                    GridPlcDataTypes.ItemsSource = PlcDataTypes;
                }

                _currentPlcTags = _excelService.ReadPlcTagsFromExcel(excelPath);
                _currentDbFields = _excelService.ReadDataBlockFieldsFromExcel(excelPath);

                _tiaService.EvaluatePlcTagRowsStatus(_currentPlcTags, projectDevicesByName);
                _tiaService.EvaluateDataBlockRowsStatus(_currentDbFields, projectDevicesByName);

                GridPlcTags.ItemsSource = null;
                GridPlcTags.ItemsSource = _currentPlcTags;

                GridDataBlocks.ItemsSource = null;
                GridDataBlocks.ItemsSource = _currentDbFields;

                var removedItems = _currentDiffs.Where(d => d.Status == DeviceDiffStatus.Removed).ToList();
                ChkDeleteRemovedDevices.IsChecked = false;

                if (removedItems.Count > 0)
                {
                    string removedNames = string.Join(", ", removedItems.Select(r => r.DeviceName));
                    TxtRemovedSummary.Text = $"Excel'den çıkarılan {removedItems.Count} cihaz bulundu: {removedNames}";
                    RemovedWarningPanel.Visibility = Visibility.Visible;

                    MessageBox.Show(
                        $"Şu cihazlar Excel'den silinmiş görünüyor:\n\n{removedNames}\n\n" +
                        "Uygulama aşamasında alt paneldeki onay kutusunu işaretlerseniz projeden silinir; " +
                        "işaretsiz bırakırsanız projede kalır ve görmezden gelinir.",
                        "Silinen Cihazlar Tespit Edildi",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    RemovedWarningPanel.Visibility = Visibility.Collapsed;
                }

                bool hasDeviceDiff = _currentDiffs.Any(d =>
                    d.Status == DeviceDiffStatus.Added ||
                    d.Status == DeviceDiffStatus.Modified ||
                    d.Status == DeviceDiffStatus.Removed);

                bool hasUdtRows = PlcDataTypes != null && PlcDataTypes.Count > 0;
                bool hasSoftwareRows = hasUdtRows ||
                                       (_currentPlcTags != null && _currentPlcTags.Count > 0) ||
                                       (_currentDbFields != null && _currentDbFields.Count > 0);

                BtnApplyChanges.IsEnabled = hasDeviceDiff || hasSoftwareRows;

                int added = _currentDiffs.Count(d => d.Status == DeviceDiffStatus.Added);
                int modified = _currentDiffs.Count(d => d.Status == DeviceDiffStatus.Modified);
                int removed = removedItems.Count;
                int udtCount = PlcDataTypes != null ? PlcDataTypes.Count : 0;
                int tagCount = _currentPlcTags != null ? _currentPlcTags.Count : 0;
                int dbCount = _currentDbFields != null ? _currentDbFields.Count : 0;

                TxtStatus.Text = $"Analiz tamamlandı -> Yeni: {added}, Değişen: {modified}, Silinen: {removed} | UDT: {udtCount}, Tag: {tagCount}, DB Satırı: {dbCount}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Excel analiz edilirken hata:\n{ex.Message}", "Analiz Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnApplyChanges_Click(object sender, RoutedEventArgs e)
        {
            bool hasDeviceDiffs = _currentDiffs != null && _currentDiffs.Count > 0;
            bool hasTagRows = _currentPlcTags != null && _currentPlcTags.Count > 0;
            bool hasDbRows = _currentDbFields != null && _currentDbFields.Count > 0;
            bool hasUdtRows = PlcDataTypes != null && PlcDataTypes.Count > 0;

            if (!hasDeviceDiffs && !hasTagRows && !hasDbRows && !hasUdtRows)
                return;

            bool deleteRemoved = ChkDeleteRemovedDevices.IsChecked == true;
            var removedItems = _currentDiffs != null
                ? _currentDiffs.Where(d => d.Status == DeviceDiffStatus.Removed).ToList()
                : new List<DeviceDiffItem>();

            if (removedItems.Count > 0)
            {
                string names = string.Join(", ", removedItems.Select(r => r.DeviceName));
                string decisionText = deleteRemoved
                    ? $"Şu cihazlar TIA Portal projesinden SİLİNECEK:\n{names}\n\nOnaylıyor musunuz?"
                    : $"Şu cihazlar Excel'den silinmiş ancak GÖRMEZDEN GELİNECEK (projede kalacak):\n{names}\n\nDevam edilsin mi?";

                var confirm = MessageBox.Show(decisionText, "Değişiklik Onayı", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes)
                    return;
            }

            SetLoadingState(true, "Cihaz değişiklikleri TIA Portal projesine uygulanıyor...");
            BtnApplyChanges.IsEnabled = false;

            try
            {
                // UI mesajının çizilmesi için 1 frame nefes aldır, Openness çağrısını aynı thread'de tut
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);

                string deviceSummary = string.Empty;
                if (hasDeviceDiffs)
                {
                    deviceSummary = await _tiaService.ApplyDeviceChangesAsync(_currentDiffs, deleteRemoved);
                }

                // Güncel proje cihaz sözlüğünü çıkar
                var projectDevicesByName = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
                if (_tiaService.CurrentProject != null && _tiaService.CurrentProject.Devices != null)
                {
                    foreach (Device dev in _tiaService.CurrentProject.Devices)
                    {
                        if (dev != null && !string.IsNullOrWhiteSpace(dev.Name) && !projectDevicesByName.ContainsKey(dev.Name))
                        {
                            projectDevicesByName[dev.Name] = dev;
                        }
                    }
                }

                int appliedUdtDevices = 0;
                int appliedTagDevices = 0;
                int appliedDbDevices = 0;

                // 1. PLC Data Types (UDT'ler önce oluşturulur ki Tag/DB referansları hazır olsun)
                if (hasUdtRows)
                {
                    var udtGroups = PlcDataTypes
                        .Where(r => r != null && !string.IsNullOrWhiteSpace(r.PlcDeviceName))
                        .GroupBy(r => r.PlcDeviceName.Trim(), StringComparer.OrdinalIgnoreCase);

                    foreach (var grp in udtGroups)
                    {
                        Device targetDevice = ResolveTargetDevice(projectDevicesByName, grp.Key);
                        if (targetDevice != null)
                        {
                            _tiaService.CreateOrUpdatePlcDataTypes(
                                targetDevice,
                                grp,
                                PromptForExistingPlcDataType);
                            appliedUdtDevices++;
                        }
                    }
                }

                // 2. PLC Tags satırlarını cihazlara göre gruplayıp projeye uygula
                if (hasTagRows)
                {
                    var tagGroups = _currentPlcTags
                        .Where(r => r != null && !string.IsNullOrWhiteSpace(r.TagName))
                        .GroupBy(r => (r.PlcDeviceName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase);

                    foreach (var grp in tagGroups)
                    {
                        Device targetDevice = ResolveTargetDevice(projectDevicesByName, grp.Key);
                        if (targetDevice != null)
                        {
                            _tiaService.CreateOrUpdatePlcTags(targetDevice, grp);
                            appliedTagDevices++;
                        }
                    }
                }

                // 3. DataBlock satırlarını cihazlara göre gruplayıp mevcut GlobalDB'ler için işle
                if (hasDbRows)
                {
                    var dbGroups = _currentDbFields
                        .Where(r => r != null && (!string.IsNullOrWhiteSpace(r.BlockName) || !string.IsNullOrWhiteSpace(r.FieldName)))
                        .GroupBy(r => (r.PlcDeviceName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase);

                    foreach (var grp in dbGroups)
                    {
                        Device targetDevice = ResolveTargetDevice(projectDevicesByName, grp.Key);
                        if (targetDevice != null)
                        {
                            PlcSoftware plcSoftware = _tiaService.GetPlcSoftware(targetDevice);
                            if (plcSoftware != null)
                            {
                                foreach (var dbGrp in grp.Where(x => !string.IsNullOrWhiteSpace(x.BlockName))
                                    .GroupBy(x => x.BlockName.Trim(), StringComparer.OrdinalIgnoreCase))
                                {
                                    string targetFolderPath = dbGrp
                                        .Select(x => ExcelDeviceService.NormalizeFolderPath(x.FolderPath))
                                        .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p)) ?? string.Empty;

                                    bool cancelRequested = false;

                                    _tiaService.CreateGlobalDbFromXml(
                                        plcSoftware,
                                        dbGrp.Key,
                                        dbGrp,
                                        targetFolderPath,
                                        (blockName, currentGroup, targetGroup) =>
                                        {
                                            string currentPath = GetBlockGroupPathText(plcSoftware.BlockGroup, currentGroup);
                                            string targetPath = GetBlockGroupPathText(plcSoftware.BlockGroup, targetGroup);

                                            // Zaten aynı klasördeyse sessizce mevcut bloğu koru
                                            if (string.Equals(currentPath, targetPath, StringComparison.OrdinalIgnoreCase))
                                                return GlobalDbConflictAction.KeepExisting;

                                            string msg =
                                                $"'{blockName}' bloğu projede zaten mevcut.\n" +
                                                $"Mevcut konum: {currentPath}\n" +
                                                $"Hedef konum:  {targetPath}\n\n" +
                                                $"Evet: Hedef klasöre taşı/yeniden import et (mevcut DB içeriği üzerine yazılır)\n" +
                                                $"Hayır: Mevcut bloğu koru ve dokunma\n" +
                                                $"İptal: Uygulama işlemini durdur";

                                            var res = MessageBox.Show(
                                                msg,
                                                "Mevcut DataBlock Çakışması",
                                                MessageBoxButton.YesNoCancel,
                                                MessageBoxImage.Warning);

                                            if (res == MessageBoxResult.Yes)
                                                return GlobalDbConflictAction.MoveToTargetFolder;

                                            if (res == MessageBoxResult.Cancel)
                                            {
                                                cancelRequested = true;
                                                return GlobalDbConflictAction.Cancel;
                                            }

                                            return GlobalDbConflictAction.KeepExisting;
                                        });

                                    if (cancelRequested)
                                        break;
                                }

                                appliedDbDevices++;
                            }
                        }
                    }
                }

                // Snapshot ve cihaz diff listesini güncelle
                if (_currentSnapshotPath != null && _currentExcelRows != null)
                {
                    _excelService.SaveSnapshot(_currentSnapshotPath, _currentExcelRows);
                }

                if (_currentDiffs != null)
                {
                    var updatedDiffs = new List<DeviceDiffItem>();
                    foreach (var d in _currentDiffs)
                    {
                        if (d.Status == DeviceDiffStatus.Removed)
                        {
                            if (!deleteRemoved && d.PreviousRow != null)
                            {
                                updatedDiffs.Add(new DeviceDiffItem
                                {
                                    Status = DeviceDiffStatus.Unchanged,
                                    CurrentRow = d.PreviousRow.Clone(),
                                    PreviousRow = d.PreviousRow.Clone()
                                });
                            }
                        }
                        else
                        {
                            var rowRef = d.CurrentRow ?? d.PreviousRow;
                            updatedDiffs.Add(new DeviceDiffItem
                            {
                                Status = DeviceDiffStatus.Unchanged,
                                CurrentRow = rowRef?.Clone(),
                                PreviousRow = rowRef?.Clone()
                            });
                        }
                    }

                    _currentDiffs = updatedDiffs;
                    GridDiffs.ItemsSource = null;
                    GridDiffs.ItemsSource = _currentDiffs;
                }

                RemovedWarningPanel.Visibility = Visibility.Collapsed;
                ChkDeleteRemovedDevices.IsChecked = false;

                // UDT, Tag ve DataBlock durumlarını yeniden değerlendirip tablolara yansıt
                if (hasUdtRows)
                {
                    foreach (var grp in PlcDataTypes
                        .Where(r => r != null)
                        .GroupBy(r => (r.PlcDeviceName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase))
                    {
                        Device targetDevice = ResolveTargetDevice(projectDevicesByName, grp.Key);
                        _tiaService.EvaluatePlcDataTypeRowsStatus(targetDevice, grp);
                    }

                    if (GridPlcDataTypes != null)
                    {
                        GridPlcDataTypes.ItemsSource = null;
                        GridPlcDataTypes.ItemsSource = PlcDataTypes;
                    }
                }

                _tiaService.EvaluatePlcTagRowsStatus(_currentPlcTags, projectDevicesByName);
                _tiaService.EvaluateDataBlockRowsStatus(_currentDbFields, projectDevicesByName);

                GridPlcTags.ItemsSource = null;
                GridPlcTags.ItemsSource = _currentPlcTags;

                GridDataBlocks.ItemsSource = null;
                GridDataBlocks.ItemsSource = _currentDbFields;

                string summary = string.IsNullOrWhiteSpace(deviceSummary)
                    ? $"İşlem tamamlandı -> UDT cihaz: {appliedUdtDevices}, Tag cihaz: {appliedTagDevices}, DB kontrol edilen cihaz: {appliedDbDevices}"
                    : $"{deviceSummary}\nUDT cihaz: {appliedUdtDevices}, Tag cihaz: {appliedTagDevices}, DB kontrol edilen cihaz: {appliedDbDevices}";

                SetLoadingState(false, summary);
                MessageBox.Show(summary, "İşlem Tamamlandı", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SetLoadingState(false, "Uygulama sırasında hata oluştu.");
                MessageBox.Show($"Değişiklikler uygulanırken hata:\n{ex.Message}", "Openness Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnApplyChanges.IsEnabled = true;
            }
        }

        private Device ResolveTargetDevice(IDictionary<string, Device> projectDevicesByName, string requestedName)
        {
            if (projectDevicesByName == null || projectDevicesByName.Count == 0 || string.IsNullOrWhiteSpace(requestedName))
                return null;

            string cleanKey = requestedName.Trim();

            if (projectDevicesByName.TryGetValue(cleanKey, out Device exact))
                return exact;

            if (projectDevicesByName.TryGetValue(cleanKey + "_Item", out Device withItemSuffix))
                return withItemSuffix;

            foreach (var kvp in projectDevicesByName)
            {
                if (string.Equals(kvp.Key, cleanKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(kvp.Key, cleanKey + "_Item", StringComparison.OrdinalIgnoreCase) ||
                    kvp.Key.StartsWith(cleanKey + "_", StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        private void DumpDeviceItems(DeviceItem item, int depth)
        {
            if (item == null) return;
            string indent = new string(' ', depth * 2);
            var sc = item.GetService<SoftwareContainer>();
            string swType = sc != null && sc.Software != null ? sc.Software.GetType().Name : "null";
            System.Diagnostics.Debug.WriteLine($"{indent}- Item: '{item.Name}' | Type: {item.GetType().Name} | Software: {swType}");

            if (item.DeviceItems != null)
            {
                foreach (DeviceItem child in item.DeviceItems)
                    DumpDeviceItems(child, depth + 1);
            }
        }

        private static string GetBlockGroupPathText(PlcBlockGroup rootGroup, PlcBlockGroup targetGroup)
        {
            if (targetGroup == null || rootGroup == null)
                return "Program blocks";

            var segments = new Stack<string>();
            IEngineeringObject current = targetGroup;

            while (current != null && current != rootGroup)
            {
                if (current is PlcBlockGroup grp)
                {
                    segments.Push(grp.Name);
                    current = grp.Parent;
                }
                else
                {
                    break;
                }
            }

            if (segments.Count == 0)
                return "Program blocks";

            return "Program blocks/" + string.Join("/", segments);
        }

        private void InitializePlcDataTypesCollection()
        {
            if (PlcDataTypes == null)
            {
                PlcDataTypes = new ObservableCollection<PlcDataTypeMemberModel>();
            }

            if (GridPlcDataTypes != null && GridPlcDataTypes.ItemsSource == null)
            {
                GridPlcDataTypes.ItemsSource = PlcDataTypes;
            }
        }

        private PlcDataTypeConflictAction PromptForExistingPlcDataType(
            string udtName,
            string existingPath,
            string targetPath)
        {
            string message = string.Format(
                "Projede '{0}' adında bir PLC Data Type zaten mevcut.\n\n" +
                "Mevcut Konum: {1}\n" +
                "Hedef Konum: {2}\n\n" +
                "Evet: Mevcut UDT'yi üzerine yaz / hedef klasöre taşı\n" +
                "Hayır: Mevcut UDT'yi koru (atla)\n" +
                "İptal: Tüm uygulama işlemini iptal et",
                udtName,
                existingPath,
                targetPath);

            MessageBoxResult result = MessageBox.Show(
                this,
                message,
                "PLC Data Type Çakışması",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
                return PlcDataTypeConflictAction.OverwriteOrMove;

            if (result == MessageBoxResult.Cancel)
                return PlcDataTypeConflictAction.Cancel;

            return PlcDataTypeConflictAction.KeepExisting;
        }

    }
}
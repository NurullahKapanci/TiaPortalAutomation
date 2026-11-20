using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using TiaPortalAutomation.Services;
using System.Collections.Generic;
using System.Linq;
using TiaPortalAutomation.Models;

namespace TiaPortalAutomation
{
    public partial class MainWindow : Window
    {
        private readonly TiaPortalService _tiaService;
        private readonly ExcelDeviceService _excelService;
        private List<DeviceRowModel> _currentExcelRows = new List<DeviceRowModel>();
        private List<DeviceDiffItem> _currentDiffs = new List<DeviceDiffItem>();
        private string _currentSnapshotPath;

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
            if (string.IsNullOrWhiteSpace(excelPath) || !File.Exists(excelPath))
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

                bool hasActionableDiff = _currentDiffs.Any(d =>
                    d.Status == DeviceDiffStatus.Added ||
                    d.Status == DeviceDiffStatus.Modified ||
                    d.Status == DeviceDiffStatus.Removed);

                BtnApplyChanges.IsEnabled = hasActionableDiff;

                int added = _currentDiffs.Count(d => d.Status == DeviceDiffStatus.Added);
                int modified = _currentDiffs.Count(d => d.Status == DeviceDiffStatus.Modified);
                int removed = removedItems.Count;

                TxtStatus.Text = $"Analiz tamamlandı -> Yeni: {added}, Değişen: {modified}, Silinen: {removed}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Excel analiz edilirken hata:\n{ex.Message}", "Analiz Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnApplyChanges_Click(object sender, RoutedEventArgs e)
        {
            if (_currentDiffs == null || _currentDiffs.Count == 0)
                return;

            bool deleteRemoved = ChkDeleteRemovedDevices.IsChecked == true;
            var removedItems = _currentDiffs.Where(d => d.Status == DeviceDiffStatus.Removed).ToList();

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
                string summary = await _tiaService.ApplyDeviceChangesAsync(_currentDiffs, deleteRemoved);

                // Silinen cihazlar görmezden gelindiyse snapshot'ta da mevcut Excel listesini koru;
                // silindiyse yeni Excel listesini snapshot olarak kaydet.
                _excelService.SaveSnapshot(_currentSnapshotPath, _currentExcelRows);

                var updatedDiffs = new List<DeviceDiffItem>();
                foreach (var d in _currentDiffs)
                {
                    if (d.Status == DeviceDiffStatus.Removed)
                    {
                        if (!deleteRemoved)
                        {
                            // Görmezden gelindiyse projede kalıyor; güncel listede kalıcı hale gelsin
                            if (d.PreviousRow != null)
                            {
                                updatedDiffs.Add(new DeviceDiffItem
                                {
                                    Status = DeviceDiffStatus.Unchanged,
                                    CurrentRow = d.PreviousRow.Clone(),
                                    PreviousRow = d.PreviousRow.Clone()
                                });
                            }
                        }
                        // deleteRemoved == true ise projeden silindi, yeni listede gösterme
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
                RemovedWarningPanel.Visibility = Visibility.Collapsed;
                ChkDeleteRemovedDevices.IsChecked = false;

                SetLoadingState(false, summary);
                MessageBox.Show(summary, "İşlem Tamamlandı", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SetLoadingState(false, "Uygulama sırasında hata oluştu.");
                BtnApplyChanges.IsEnabled = true;
                MessageBox.Show($"Cihazlar uygulanırken hata:\n{ex.Message}", "Openness Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnReadTypeIds_Click(object sender, RoutedEventArgs e)
        {
            if (_tiaService == null || !_tiaService.HasOpenProject)
            {
                MessageBox.Show("Önce açık bir TIA Portal projesi olmalıdır.", "Proje Yok", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string output = _tiaService.GetProjectDeviceTypeIdentifiers();
                ShowCopyableOutputWindow("TIA Portal TypeIdentifier Çıktısı", output);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"TypeIdentifier okunurken hata:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowCopyableOutputWindow(string title, string content)
        {
            var win = new Window
            {
                Title = title,
                Width = 760,
                Height = 460,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = System.Windows.Media.Brushes.Black
            };

            var txtBox = new System.Windows.Controls.TextBox
            {
                Text = content,
                IsReadOnly = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
                FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                FontSize = 13,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 31, 36)),
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(228, 230, 235)),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12)
            };

            win.Content = txtBox;
            win.ShowDialog();
        }
    }
}
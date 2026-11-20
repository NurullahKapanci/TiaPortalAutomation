using Siemens.Engineering;
using Siemens.Engineering.HW;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TiaPortalAutomation.Models;
using System.Text.RegularExpressions;

namespace TiaPortalAutomation.Services
{
    public class TiaPortalService : IDisposable
    {
        private TiaPortal _tiaInstance;
        private Project _currentProject;
        private bool _isDisposed;

        public TiaPortal TiaInstance
        {
            get => _tiaInstance;
            private set
            {
                if (_tiaInstance != null)
                {
                    _tiaInstance.Disposed -= OnTiaPortalDisposed;
                }

                _tiaInstance = value;

                if (_tiaInstance != null)
                {
                    _tiaInstance.Disposed += OnTiaPortalDisposed;
                }
            }
        }

        public Project CurrentProject
        {
            get => _currentProject;
            private set => _currentProject = value;
        }

        public bool IsConnected => !_isDisposed && TiaInstance != null;
        public bool HasOpenProject => !_isDisposed && CurrentProject != null;

        private void OnTiaPortalDisposed(object sender, EventArgs e)
        {
            _currentProject = null;
            _tiaInstance = null;
        }

        public Task StartTiaPortalAsync(bool withUserInterface = false)
        {
            return Task.Run(() =>
            {
                if (_isDisposed)
                    throw new ObjectDisposedException(nameof(TiaPortalService));

                if (TiaInstance != null)
                    return;

                TiaPortalMode mode = withUserInterface
                    ? TiaPortalMode.WithUserInterface
                    : TiaPortalMode.WithoutUserInterface;

                TiaInstance = new TiaPortal(mode);
            });
        }

        public Task CreateNewProjectAsync(string targetDirectory, string projectName, bool withUi = false)
        {
            return Task.Run(async () =>
            {
                if (_isDisposed)
                    throw new ObjectDisposedException(nameof(TiaPortalService));

                if (TiaInstance == null)
                {
                    await StartTiaPortalAsync(withUi);
                }

                CloseCurrentProject();

                DirectoryInfo dirInfo = new DirectoryInfo(targetDirectory);
                if (!dirInfo.Exists)
                {
                    dirInfo.Create();
                }

                Project createdProject = TiaInstance.Projects.Create(dirInfo, projectName);
                createdProject.Save();
                CurrentProject = createdProject;
            });
        }

        public Task OpenExistingProjectAsync(string projectFilePath, bool withUi = false)
        {
            return Task.Run(async () =>
            {
                if (_isDisposed)
                    throw new ObjectDisposedException(nameof(TiaPortalService));

                if (!File.Exists(projectFilePath))
                {
                    throw new FileNotFoundException("Proje dosyası bulunamadı.", projectFilePath);
                }

                if (TiaInstance == null)
                {
                    await StartTiaPortalAsync(withUi);
                }

                CloseCurrentProject();

                string fileToOpen = ResolveProjectTargetFile(projectFilePath);
                FileInfo fileInfo = new FileInfo(fileToOpen);

                Project openedProject = TiaInstance.Projects.Open(fileInfo);
                if (openedProject == null)
                {
                    throw new InvalidOperationException("TIA Portal projeyi açamadı (boş referans döndü).");
                }

                CurrentProject = openedProject;
            });
        }

        /// <summary>
        /// .ap21 seçildiğinde aynı dizinde .als21 varsa onu, yoksa .ap21 yolunu döndürür.
        /// </summary>
        private static string ResolveProjectTargetFile(string selectedFilePath)
        {
            string ext = Path.GetExtension(selectedFilePath);
            if (string.Equals(ext, ".als21", StringComparison.OrdinalIgnoreCase))
            {
                return selectedFilePath;
            }

            string directory = Path.GetDirectoryName(selectedFilePath);
            string baseName = Path.GetFileNameWithoutExtension(selectedFilePath);

            if (!string.IsNullOrEmpty(directory))
            {
                string alsCandidate = Path.Combine(directory, baseName + ".als21");
                if (File.Exists(alsCandidate))
                {
                    return alsCandidate;
                }

                string anyAls = Directory.GetFiles(directory, "*.als21").FirstOrDefault();
                if (!string.IsNullOrEmpty(anyAls))
                {
                    return anyAls;
                }
            }

            return selectedFilePath;
        }

        public void CloseCurrentProject()
        {
            Project projectToClose = _currentProject;
            _currentProject = null;

            if (projectToClose == null || _tiaInstance == null)
                return;

            try
            {
                projectToClose.Close();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (EngineeringException)
            {
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            CloseCurrentProject();

            if (_tiaInstance != null)
            {
                try
                {
                    _tiaInstance.Disposed -= OnTiaPortalDisposed;
                    _tiaInstance.Dispose();
                }
                catch (ObjectDisposedException)
                {
                }
                catch (EngineeringException)
                {
                }
                finally
                {
                    _tiaInstance = null;
                }
            }
        }

        /// <summary>
        /// Analiz edilen cihaz farklarını açık TIA Portal projesine uygular.
        /// removeDeletedDevices = true ise Excel'den silinen cihazlar projeden de kaldırılır.
        /// </summary>
        public Task<string> ApplyDeviceChangesAsync(IEnumerable<DeviceDiffItem> diffItems, bool removeDeletedDevices)
        {
            return Task.Run(() =>
            {
                if (_isDisposed || CurrentProject == null)
                    throw new InvalidOperationException("Açık bir TIA Portal projesi bulunmuyor.");

                int addedCount = 0;
                int modifiedCount = 0;
                int removedCount = 0;
                int skippedCount = 0;

                var existingByName = CurrentProject.Devices
                    .ToDictionary(d => d.Name, d => d, StringComparer.OrdinalIgnoreCase);

                foreach (var item in diffItems)
                {
                    switch (item.Status)
                    {
                        case DeviceDiffStatus.Added:
                            if (item.CurrentRow != null)
                            {
                                if (existingByName.ContainsKey(item.CurrentRow.DeviceName.Trim()))
                                {
                                    // Cihaz projede zaten mevcutsa hata fırlatmak yerine atla
                                    skippedCount++;
                                }
                                else
                                {
                                    AddDeviceToProject(item.CurrentRow, existingByName);
                                    addedCount++;
                                }
                            }
                            break;

                        case DeviceDiffStatus.Modified:
                            if (item.CurrentRow != null)
                            {
                                Device existingModDevice = FindMatchingDevice(item.CurrentRow, existingByName);
                                if (existingModDevice != null)
                                {
                                    string dictKey = existingByName.FirstOrDefault(x => x.Value == existingModDevice).Key;
                                    existingModDevice.Delete();
                                    if (!string.IsNullOrEmpty(dictKey))
                                        existingByName.Remove(dictKey);
                                }
                                AddDeviceToProject(item.CurrentRow, existingByName);
                                modifiedCount++;
                            }
                            break;

                        case DeviceDiffStatus.Removed:
                            if (removeDeletedDevices && item.PreviousRow != null)
                            {
                                Device existingDelDevice = FindMatchingDevice(item.PreviousRow, existingByName);
                                if (existingDelDevice != null)
                                {
                                    string dictKey = existingByName.FirstOrDefault(x => x.Value == existingDelDevice).Key;
                                    existingDelDevice.Delete();
                                    if (!string.IsNullOrEmpty(dictKey))
                                        existingByName.Remove(dictKey);
                                    removedCount++;
                                }
                                else
                                {
                                    skippedCount++;
                                }
                            }
                            else
                            {
                                skippedCount++;
                            }
                            break;

                        case DeviceDiffStatus.Unchanged:
                        default:
                            skippedCount++;
                            break;
                    }
                }

                if (addedCount > 0 || modifiedCount > 0 || removedCount > 0)
                {
                    CurrentProject.Save();
                }

                return $"Tamamlandı -> Eklenen: {addedCount}, Güncellenen: {modifiedCount}, Silinen: {removedCount}, Atlanan/Görmezden Gelinen: {skippedCount}";
            });
        }

        private void AddDeviceToProject(DeviceRowModel row, Dictionary<string, Device> existingByName)
        {
            string baseName = row.DeviceName.Trim();
            if (existingByName.ContainsKey(baseName))
            {
                throw new InvalidOperationException($"Projede '{baseName}' adlı cihaz zaten mevcut.");
            }

            string itemName = $"{baseName}_Item";
            string orderNumber = row.OrderNumber.Trim();
            string rawVersion = row.Version?.Trim();

            Device createdDevice = null;
            Exception lastError = null;

            if (IsLatestVersionRequested(rawVersion))
            {
                // En güncel sürümden başlayarak katalogda eşleşeni bulana kadar dene
                foreach (string candidateVersion in GetCandidateVersionsForOrder(orderNumber))
                {
                    string candidateTypeId = $"OrderNumber:{orderNumber}/{candidateVersion}";
                    try
                    {
                        createdDevice = CurrentProject.Devices.CreateWithItem(candidateTypeId, baseName, itemName);
                        if (createdDevice != null)
                            break;
                    }
                    catch (Exception ex)
                    {
                        lastError = ex;
                    }
                }

                // Sürüm soneksiz de denenebiliyorsa son çare olarak dene
                if (createdDevice == null)
                {
                    try
                    {
                        createdDevice = CurrentProject.Devices.CreateWithItem($"OrderNumber:{orderNumber}", baseName, itemName);
                    }
                    catch (Exception ex)
                    {
                        lastError = ex;
                    }
                }
            }
            else
            {
                string typeIdentifier = $"OrderNumber:{orderNumber}/{rawVersion}";
                try
                {
                    createdDevice = CurrentProject.Devices.CreateWithItem(typeIdentifier, baseName, itemName);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    try
                    {
                        createdDevice = CurrentProject.Devices.CreateWithItem($"OrderNumber:{orderNumber}", baseName, itemName);
                    }
                    catch (Exception innerEx)
                    {
                        lastError = innerEx;
                    }
                }
            }

            if (createdDevice == null)
            {
                string detail = lastError != null ? $"\nDetay: {lastError.Message}" : string.Empty;
                throw new InvalidOperationException(
                    $"'{row.DeviceName}' ({orderNumber}) cihazı uygun sürümle oluşturulamadı. Katalogdaki sürümleri kontrol edin.{detail}");
            }

            existingByName[createdDevice.Name] = createdDevice;
        }

        private Device FindMatchingDevice(DeviceRowModel targetRow, Dictionary<string, Device> existingByName)
        {
            if (targetRow == null) return null;

            string targetName = targetRow.DeviceName?.Trim();
            if (!string.IsNullOrWhiteSpace(targetName) && existingByName.TryGetValue(targetName, out Device exactMatch))
            {
                return exactMatch;
            }

            string targetOrder = targetRow.OrderNumber?.Trim();

            foreach (Device dev in existingByName.Values)
            {
                // Alt item adlarında verilen isim geçiyor mu kontrol et
                bool matchesSubItemName = !string.IsNullOrWhiteSpace(targetName) &&
                    dev.DeviceItems.Any(i => string.Equals(i.Name?.Trim(), targetName, StringComparison.OrdinalIgnoreCase));

                if (matchesSubItemName)
                    return dev;

                // OrderNumber eşleşmesi kontrol et
                if (!string.IsNullOrWhiteSpace(targetOrder))
                {
                    bool matchesOrder = dev.DeviceItems.Any(i =>
                        !string.IsNullOrEmpty(i.TypeIdentifier) &&
                        i.TypeIdentifier.IndexOf(targetOrder, StringComparison.OrdinalIgnoreCase) >= 0);

                    if (matchesOrder && string.Equals(dev.Name, targetName, StringComparison.OrdinalIgnoreCase))
                        return dev;
                }
            }

            return null;
        }

        public string GetProjectDeviceTypeIdentifiers()
        {
            if (_isDisposed || CurrentProject == null)
                return "Açık proje yok.";

            var sb = new StringBuilder();

            foreach (Device device in CurrentProject.Devices)
            {
                sb.AppendLine($"Device Name: {device.Name}");

                foreach (DeviceItem item in device.DeviceItems)
                {
                    sb.AppendLine($"   Item Name: {item.Name} | TypeIdentifier: {item.TypeIdentifier}");

                    foreach (DeviceItem subItem in item.DeviceItems)
                    {
                        sb.AppendLine($"      SubItem Name: {subItem.Name} | TypeIdentifier: {subItem.TypeIdentifier}");
                    }
                }
            }

            return sb.Length > 0 ? sb.ToString() : "Projede kayıtlı cihaz bulunamadı.";
        }

        public bool DeviceExistsInProject(DeviceRowModel row)
        {
            if (_isDisposed || CurrentProject == null || row == null)
                return false;

            var existingByName = CurrentProject.Devices
                .ToDictionary(d => d.Name, d => d, StringComparer.OrdinalIgnoreCase);

            return FindMatchingDevice(row, existingByName) != null;
        }

        public HashSet<string> GetExistingDeviceNames()
        {
            if (_isDisposed || CurrentProject == null)
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            return new HashSet<string>(
                CurrentProject.Devices.Select(d => d.Name),
                StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsLatestVersionRequested(string version)
        {
            if (string.IsNullOrWhiteSpace(version))
                return true;

            string normalized = version.Trim().ToLowerInvariant();
            return normalized == "son" || normalized == "latest";
        }

        private IEnumerable<string> GetCandidateVersionsForOrder(string orderNumber)
        {
            var versions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Açık projedeki cihazların TypeIdentifier değerlerinden sürümleri topla
            if (CurrentProject != null && !string.IsNullOrWhiteSpace(orderNumber))
            {
                foreach (Device dev in CurrentProject.Devices)
                {
                    foreach (DeviceItem item in dev.DeviceItems)
                    {
                        string typeId = item.TypeIdentifier;
                        if (string.IsNullOrWhiteSpace(typeId))
                            continue;

                        if (typeId.IndexOf(orderNumber, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            int slashIdx = typeId.LastIndexOf('/');
                            if (slashIdx >= 0 && slashIdx < typeId.Length - 1)
                            {
                                string verPart = typeId.Substring(slashIdx + 1).Trim();
                                if (!string.IsNullOrEmpty(verPart))
                                    versions.Add(verPart);
                            }
                        }
                    }
                }
            }

            // 2. Yaygın firmware sürümlerini yedek aday olarak ekle
            string[] commonVersions =
            {
                "V4.0", "V3.1", "V3.0",
                "V2.9", "V2.8", "V2.6", "V2.5", "V2.1", "V2.0",
                "V1.8", "V1.6", "V1.5", "V1.2", "V1.0"
            };

            foreach (string v in commonVersions)
            {
                versions.Add(v);
            }

            // En yüksek sürümden en düşüğe sırala
            return versions
                .OrderByDescending(v => ParseVersionRank(v))
                .ThenByDescending(v => v, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Version ParseVersionRank(string rawVersion)
        {
            if (string.IsNullOrWhiteSpace(rawVersion))
                return new Version(0, 0);

            Match m = Regex.Match(rawVersion, @"(\d+(?:\.\d+){0,3})");
            if (!m.Success)
                return new Version(0, 0);

            string[] parts = m.Value.Split('.');
            int major = parts.Length > 0 && int.TryParse(parts[0], out int ma) ? ma : 0;
            int minor = parts.Length > 1 && int.TryParse(parts[1], out int mi) ? mi : 0;
            int build = parts.Length > 2 && int.TryParse(parts[2], out int bu) ? bu : 0;
            int rev = parts.Length > 3 && int.TryParse(parts[3], out int re) ? re : 0;

            if (build > 0 && rev > 0)
                return new Version(major, minor, build, rev);
            if (build > 0)
                return new Version(major, minor, build);

            return new Version(major, minor);
        }

    }
}
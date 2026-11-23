using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Documents;
using TiaPortalAutomation.Models;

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
                                if (FindMatchingDevice(existingByName, item.CurrentRow.DeviceName) != null)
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
                                bool hardwareChanged = item.PreviousRow == null ||
                                    !string.Equals(item.PreviousRow.HardwareKey, item.CurrentRow.HardwareKey, StringComparison.Ordinal);

                                Device targetDevice = FindMatchingDevice(existingByName, item.CurrentRow.DeviceName);

                                if (hardwareChanged)
                                {
                                    if (targetDevice != null)
                                    {
                                        string dictKey = existingByName.FirstOrDefault(x => x.Value == targetDevice).Key;
                                        targetDevice.Delete();
                                        if (!string.IsNullOrEmpty(dictKey))
                                            existingByName.Remove(dictKey);
                                    }

                                    AddDeviceToProject(item.CurrentRow, existingByName);
                                    targetDevice = FindMatchingDevice(existingByName, item.CurrentRow.DeviceName);
                                }
                                else if (targetDevice == null)
                                {
                                    AddDeviceToProject(item.CurrentRow, existingByName);
                                    targetDevice = FindMatchingDevice(existingByName, item.CurrentRow.DeviceName);
                                }

                                ApplyDeviceConfiguration(targetDevice, item.CurrentRow);
                                modifiedCount++;
                            }
                            break;

                        case DeviceDiffStatus.Removed:
                            if (removeDeletedDevices && item.PreviousRow != null)
                            {
                                Device existingDelDevice = FindMatchingDevice(existingByName, item.PreviousRow.DeviceName);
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

        public Device FindMatchingDevice(
    IDictionary<string, Device> projectDevicesByName,
    string requestedDeviceName)
        {
            if (projectDevicesByName == null || string.IsNullOrWhiteSpace(requestedDeviceName))
                return null;

            string key = requestedDeviceName.Trim();

            Device exactMatch;
            if (projectDevicesByName.TryGetValue(key, out exactMatch) && exactMatch != null)
                return exactMatch;

            string withItemSuffix = key + "_Item";
            if (projectDevicesByName.TryGetValue(withItemSuffix, out exactMatch) && exactMatch != null)
                return exactMatch;

            foreach (var kvp in projectDevicesByName)
            {
                if (kvp.Value == null || string.IsNullOrWhiteSpace(kvp.Key))
                    continue;

                string candidateName = kvp.Key.Trim();
                if (string.Equals(candidateName, key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(candidateName, withItemSuffix, StringComparison.OrdinalIgnoreCase) ||
                    candidateName.StartsWith(key + "_", StringComparison.OrdinalIgnoreCase) ||
                    candidateName.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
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
            if (_isDisposed || CurrentProject == null || row == null || string.IsNullOrWhiteSpace(row.DeviceName))
                return false;

            var existingByName = new System.Collections.Generic.Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
            if (CurrentProject.Devices != null)
            {
                foreach (Device d in CurrentProject.Devices)
                {
                    if (d != null && !string.IsNullOrWhiteSpace(d.Name) && !existingByName.ContainsKey(d.Name))
                    {
                        existingByName[d.Name] = d;
                    }
                }
            }

            return FindMatchingDevice(existingByName, row.DeviceName) != null;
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

        private Subnet GetOrCreateSubnet(string subnetName)
        {
            if (CurrentProject == null || string.IsNullOrWhiteSpace(subnetName))
                return null;

            string cleanName = subnetName.Trim();

            Subnet existing = CurrentProject.Subnets
                .FirstOrDefault(s => string.Equals(s.Name, cleanName, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
                return existing;

            return CurrentProject.Subnets.Create("System:Subnet.Ethernet", cleanName);
        }

        private DeviceItem FindEthernetInterfaceItem(Device device)
        {
            if (device == null) return null;

            foreach (DeviceItem item in device.DeviceItems)
            {
                if (item.GetService<NetworkInterface>() != null)
                    return item;

                foreach (DeviceItem subItem in item.DeviceItems)
                {
                    if (subItem.GetService<NetworkInterface>() != null)
                        return subItem;
                }
            }

            return null;
        }

        private void ApplyNetworkConfiguration(Device device, DeviceRowModel row)
        {
            bool hasSubnet = !string.IsNullOrWhiteSpace(row.SubnetName);
            bool hasIp = !string.IsNullOrWhiteSpace(row.IpAddress);

            if (!hasSubnet && !hasIp)
                return;

            DeviceItem netItem = FindEthernetInterfaceItem(device);
            if (netItem == null)
                return;

            var networkInterface = netItem.GetService<NetworkInterface>();
            if (networkInterface == null)
                return;

            Node primaryNode = networkInterface.Nodes.FirstOrDefault();
            if (primaryNode == null)
                return;

            if (hasSubnet)
            {
                Subnet subnet = GetOrCreateSubnet(row.SubnetName);
                if (subnet != null &&
                    (primaryNode.ConnectedSubnet == null ||
                     !string.Equals(primaryNode.ConnectedSubnet.Name, subnet.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    primaryNode.ConnectToSubnet(subnet);
                }
            }

            if (hasIp)
            {
                string ip = row.IpAddress.Trim();
                string mask = string.IsNullOrWhiteSpace(row.SubnetMask) ? "255.255.255.0" : row.SubnetMask.Trim();

                TrySetAttribute(primaryNode, "Address", ip);
                TrySetAttribute(primaryNode, "SubnetMask", mask);
            }
        }

        private void ApplyComment(Device device, string comment)
        {
            if (device == null || comment == null)
                return;

            string cleanComment = comment.Trim();
            TrySetCommentAttribute(device, cleanComment);

            foreach (DeviceItem item in device.DeviceItems)
            {
                TrySetCommentAttribute(item, cleanComment);

                foreach (DeviceItem subItem in item.DeviceItems)
                {
                    TrySetCommentAttribute(subItem, cleanComment);
                }
            }
        }

        private void TrySetCommentAttribute(IEngineeringObject target, string text)
        {
            if (target == null) return;

            try
            {
                var currentVal = target.GetAttribute("Comment");
                if (currentVal is MultilingualText mlText)
                {
                    var item = mlText.Items.FirstOrDefault();
                    if (item != null)
                    {
                        item.Text = text;
                    }
                    return;
                }

                target.SetAttribute("Comment", text);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Comment yazılamadı ({target?.GetType().Name}): {ex.Message}");
            }
        }

        private void TrySetAttribute(IEngineeringObject target, string attributeName, object value)
        {
            if (target == null || string.IsNullOrWhiteSpace(attributeName) || value == null)
                return;

            try
            {
                target.SetAttribute(attributeName, value);
            }
            catch
            {
                // Sürüm/donanıma göre desteklenmeyen attribute'larda devam et
            }
        }

        private void ApplyDeviceConfiguration(Device device, DeviceRowModel row)
        {
            if (device == null || row == null) return;

            ApplyNetworkConfiguration(device, row);
            ApplyComment(device, row.Comment);
        }

        public PlcSoftware GetPlcSoftware(Device device)
        {
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies()
        .Where(a => a.GetName().Name != null && a.GetName().Name.Contains("Siemens.Engineering")))
            {
                System.Diagnostics.Debug.WriteLine($"[ASM] {asm.GetName().Name} | Ver={asm.GetName().Version} | Loc={asm.Location}");
            }

            if (device == null || device.DeviceItems == null)
                return null;

            PlcSoftware found = FindPlcSoftwareInCollection(device.DeviceItems);
            if (found != null)
                return found;

            return null;
        }

        private PlcSoftware FindPlcSoftwareInCollection(DeviceItemComposition items)
        {
            if (items == null)
                return null;

            foreach (DeviceItem item in items)
            {
                if (item == null)
                    continue;

                var sc = item.GetService<SoftwareContainer>();
                if (sc == null)
                {
                    System.Diagnostics.Debug.WriteLine($"[GetPlcSoftware] Item='{item.Name}' -> SoftwareContainer is NULL");
                }
                else if (sc.Software == null)
                {
                    System.Diagnostics.Debug.WriteLine($"[GetPlcSoftware] Item='{item.Name}' -> sc.Software is NULL");
                }
                else
                {
                    PlcSoftware plc = sc.Software as PlcSoftware;
                    if (plc != null)
                        return plc;

                    System.Diagnostics.Debug.WriteLine(
                        $"[GetPlcSoftware] Item='{item.Name}' -> sc.Software type='{sc.Software.GetType().FullName}' (not PlcSoftware)");
                }

                if (item.DeviceItems != null && item.DeviceItems.Count > 0)
                {
                    PlcSoftware childPlc = FindPlcSoftwareInCollection(item.DeviceItems);
                    if (childPlc != null)
                        return childPlc;
                }
            }

            return null;
        }
        
        private PlcTagTable GetOrCreateTagTable(PlcSoftware plcSoftware, string tableName)
        {
            if (plcSoftware == null) return null;

            string cleanName = string.IsNullOrWhiteSpace(tableName) ? "Default tag table" : tableName.Trim();

            var existing = plcSoftware.TagTableGroup.TagTables
                .FirstOrDefault(t => string.Equals(t.Name, cleanName, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
                return existing;

            return plcSoftware.TagTableGroup.TagTables.Create(cleanName);
        }

        public void CreateOrUpdatePlcTags(Device targetDevice, System.Collections.Generic.IEnumerable<PlcTagRowModel> tagRows)
        {
            PlcSoftware plcSoftware = GetPlcSoftware(targetDevice);
            if (plcSoftware == null || tagRows == null) return;

            foreach (var row in tagRows)
            {
                if (row == null || string.IsNullOrWhiteSpace(row.TagName)) continue;

                PlcTagTable tagTable = GetOrCreateTagTable(plcSoftware, row.TagTableName);
                if (tagTable == null) continue;

                string cleanTagName = row.TagName.Trim();
                PlcTag existingTag = tagTable.Tags
                    .FirstOrDefault(t => string.Equals(t.Name, cleanTagName, StringComparison.OrdinalIgnoreCase));

                if (existingTag == null)
                {
                    existingTag = tagTable.Tags.Create(cleanTagName);
                }

                if (!string.IsNullOrWhiteSpace(row.DataType))
                {
                    string desiredType = row.DataType.Trim();
                    if (!string.Equals(existingTag.DataTypeName, desiredType, StringComparison.OrdinalIgnoreCase))
                    {
                        existingTag.DataTypeName = desiredType;
                    }
                }

                if (!string.IsNullOrWhiteSpace(row.LogicalAddress))
                {
                    string desiredAddress = row.LogicalAddress.Trim();
                    if (!string.Equals(existingTag.LogicalAddress, desiredAddress, StringComparison.OrdinalIgnoreCase))
                    {
                        existingTag.LogicalAddress = desiredAddress;
                    }
                }

                if (!string.IsNullOrWhiteSpace(row.Comment))
                {
                    SetMultilingualComment(existingTag, row.Comment.Trim());
                }
            }
        }

        public GlobalDB GetOrCreateGlobalDb(PlcSoftware plcSoftware, string blockName)
        {
            if (plcSoftware == null || string.IsNullOrWhiteSpace(blockName))
                return null;

            string cleanName = blockName.Trim();

            PlcBlock existingBlock = FindPlcBlockRecursive(plcSoftware.BlockGroup, cleanName);
            return existingBlock as GlobalDB;
        }

        public GlobalDB CreateGlobalDbFromXml(PlcSoftware plcSoftware, string blockName, IEnumerable<DataBlockFieldModel> fields = null)
        {
            if (plcSoftware == null || plcSoftware.BlockGroup == null || string.IsNullOrWhiteSpace(blockName))
                return null;

            string cleanName = blockName.Trim();

            // Önce varsa mevcut bloğu döndür
            PlcBlock existing = FindPlcBlockRecursive(plcSoftware.BlockGroup, cleanName);
            if (existing is GlobalDB existingDb)
                return existingDb;

            // Geçerli bir TIA Portal V21 Global DB XML'i üret ve Import et
            string tempXmlPath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"{cleanName}_{Guid.NewGuid():N}.xml");

            try
            {
                string xmlContent = BuildGlobalDbXml(cleanName, fields);
                System.IO.File.WriteAllText(tempXmlPath, xmlContent, System.Text.Encoding.UTF8);

                IList<PlcBlock> importedBlocks = plcSoftware.BlockGroup.Blocks.Import(
                    new System.IO.FileInfo(tempXmlPath),
                    Siemens.Engineering.ImportOptions.Override);

                if (importedBlocks != null)
                {
                    foreach (PlcBlock blk in importedBlocks)
                    {
                        if (blk is GlobalDB createdDb)
                            return createdDb;
                    }
                }

                // Import sonrası koleksiyondan tekrar bul
                PlcBlock afterImport = FindPlcBlockRecursive(plcSoftware.BlockGroup, cleanName);
                return afterImport as GlobalDB;
            }
            finally
            {
                if (System.IO.File.Exists(tempXmlPath))
                {
                    try { System.IO.File.Delete(tempXmlPath); } catch { }
                }
            }
        }

        private string BuildGlobalDbXml(string blockName, System.Collections.Generic.IEnumerable<DataBlockFieldModel> fields)
        {
            string safeBlockName = System.Security.SecurityElement.Escape(blockName ?? "GlobalDB_1");
            var membersBuilder = new System.Text.StringBuilder();

            if (fields != null)
            {
                foreach (var field in fields)
                {
                    if (field == null)
                        continue;

                    string rawMemberName = field.GetType().GetProperty("FieldName")?.GetValue(field)?.ToString()
                        ?? field.GetType().GetProperty("MemberName")?.GetValue(field)?.ToString()
                        ?? field.GetType().GetProperty("Name")?.GetValue(field)?.ToString();

                    string rawDataType = field.GetType().GetProperty("DataType")?.GetValue(field)?.ToString()
                        ?? field.GetType().GetProperty("Datatype")?.GetValue(field)?.ToString()
                        ?? "Bool";

                    if (string.IsNullOrWhiteSpace(rawMemberName))
                        continue;

                    string safeMemberName = System.Security.SecurityElement.Escape(rawMemberName.Trim());
                    string safeDataType = System.Security.SecurityElement.Escape(rawDataType.Trim());

                    membersBuilder.AppendLine($"            <Member Name=\"{safeMemberName}\" Datatype=\"{safeDataType}\" />");
                }
            }

            string sectionContent = membersBuilder.Length > 0
                ? $"<Section Name=\"Static\">\n{membersBuilder.ToString().TrimEnd()}\n          </Section>"
                : "<Section Name=\"Static\" />";

            return $@"<?xml version=""1.0"" encoding=""utf-8""?>
<Document>
  <Engineering version=""V21"" />
  <SW.Blocks.GlobalDB ID=""0"">
    <AttributeList>
      <AutoNumber>true</AutoNumber>
      <DBAccessibleFromOPCUA>true</DBAccessibleFromOPCUA>
      <DBAccessibleFromWebserver>true</DBAccessibleFromWebserver>
      <HeaderAuthor />
      <HeaderFamily />
      <HeaderName />
      <HeaderVersion>0.1</HeaderVersion>
      <Interface>
        <Sections xmlns=""http://www.siemens.com/automation/Openness/SW/Interface/v5"">
          {sectionContent}
        </Sections>
      </Interface>
      <IsOnlyStoredInLoadMemory>false</IsOnlyStoredInLoadMemory>
      <IsRetainMemResEnabled>false</IsRetainMemResEnabled>
      <IsWriteProtectedInAS>false</IsWriteProtectedInAS>
      <MemoryLayout>Optimized</MemoryLayout>
      <MemoryReserve>100</MemoryReserve>
      <Name>{safeBlockName}</Name>
      <Namespace />
      <ProgrammingLanguage>DB</ProgrammingLanguage>
    </AttributeList>
    <ObjectList>
      <MultilingualText ID=""1"" CompositionName=""Comment"">
        <ObjectList>
          <MultilingualTextItem ID=""2"" CompositionName=""Items"">
            <AttributeList>
              <Culture>en-US</Culture>
              <Text />
            </AttributeList>
          </MultilingualTextItem>
        </ObjectList>
      </MultilingualText>
      <MultilingualText ID=""3"" CompositionName=""Title"">
        <ObjectList>
          <MultilingualTextItem ID=""4"" CompositionName=""Items"">
            <AttributeList>
              <Culture>en-US</Culture>
              <Text />
            </AttributeList>
          </MultilingualTextItem>
        </ObjectList>
      </MultilingualText>
    </ObjectList>
  </SW.Blocks.GlobalDB>
</Document>";
        }

        private PlcBlock FindPlcBlockRecursive(PlcBlockGroup group, string blockName)
        {
            if (group == null)
                return null;

            if (group.Blocks != null)
            {
                PlcBlock directMatch = group.Blocks
                    .FirstOrDefault(b => b != null && string.Equals(b.Name, blockName, StringComparison.OrdinalIgnoreCase));
                if (directMatch != null)
                    return directMatch;
            }

            if (group.Groups != null)
            {
                foreach (PlcBlockUserGroup subGroup in group.Groups)
                {
                    PlcBlock foundInSub = FindPlcBlockRecursive(subGroup, blockName);
                    if (foundInSub != null)
                        return foundInSub;
                }
            }

            return null;
        }

        public void CreateOrUpdateDataBlocks(Device targetDevice, System.Collections.Generic.IEnumerable<DataBlockFieldModel> dbRows)
        {
            PlcSoftware plcSoftware = GetPlcSoftware(targetDevice);
            if (plcSoftware == null || dbRows == null) return;

            foreach (var row in dbRows)
            {
                if (row == null) continue;
                if (string.IsNullOrWhiteSpace(row.BlockName) && string.IsNullOrWhiteSpace(row.FieldName))
                    continue;

                string blockName = string.IsNullOrWhiteSpace(row.BlockName)
                    ? "DB_Process"
                    : row.BlockName.Trim();

                GlobalDB globalDb = GetOrCreateGlobalDb(plcSoftware, blockName);
                if (globalDb == null) continue;

                // DataBlockFieldModel içinde FieldName / DataType varsa:
                // Not: TIA Portal Openness'ta GlobalDB interface üyeleri (PlcStruct / Member) sürüme göre
                // globalDb.Interface / globalDb.Members üzerinden yönetilir; projendeki DataBlockFieldModel
                // alanlarını paylaşırsan doğrudan üye ekleme/güncelleme bloğunu da birebir yazabiliriz.
            }
        }

        public GlobalDB ImportGlobalDbFromXml(PlcSoftware plcSoftware, string blockName, string xmlFilePath)
        {
            if (plcSoftware == null || string.IsNullOrWhiteSpace(blockName) || string.IsNullOrWhiteSpace(xmlFilePath))
                return null;

            if (!File.Exists(xmlFilePath))
                throw new FileNotFoundException("DB XML şablon dosyası bulunamadı.", xmlFilePath);

            IList<PlcBlock> importedBlocks = plcSoftware.BlockGroup.Blocks.Import(
                new FileInfo(xmlFilePath),
                ImportOptions.Override);

            return importedBlocks?.FirstOrDefault(b => b is GlobalDB) as GlobalDB;
        }

        public void CreateGlobalDbFromFields(Device targetDevice, string blockName, IEnumerable<DataBlockFieldModel> fields)
        {
            PlcSoftware plcSoftware = GetPlcSoftware(targetDevice);
            if (plcSoftware == null || string.IsNullOrWhiteSpace(blockName))
                return;

            var fieldList = fields?.Where(f => !string.IsNullOrWhiteSpace(f.FieldName)).ToList() ?? new List<DataBlockFieldModel>();
            if (fieldList.Count == 0) return;

            GlobalDB db = GetOrCreateGlobalDb(plcSoftware, blockName);
            if (db == null) return;

            // İstersen önce mevcut bir DB'yi Export edip XML şablonunu inceleyebilir,
            // ardından alanları dinamik üreten XML Import akışına bağlayabilirsin.
            foreach (var field in fieldList)
            {
                if (!string.IsNullOrWhiteSpace(field.Comment))
                {
                    SetMultilingualComment(db, field.Comment.Trim());
                }
            }
        }

        private void SetMultilingualComment(IEngineeringObject target, string commentText)
        {
            if (target == null) return;

            try
            {
                var commentObj = target.GetAttribute("Comment") as MultilingualText;
                var item = commentObj?.Items?.FirstOrDefault();
                if (item != null)
                {
                    item.Text = commentText;
                }
            }
            catch
            {
                // Nesne desteklemiyorsa atla
            }
        }

        public void ApplyPlcSoftwareFromExcel(
    string excelFilePath,
    IDictionary<string, Device> projectDevicesByName,
    string dbXmlTemplatePath = null)
        {
            if (string.IsNullOrWhiteSpace(excelFilePath) || projectDevicesByName == null)
                return;

            var excelService = new ExcelDeviceService();

            // 1. PLC Tag'leri uygula
            List<PlcTagRowModel> tagRows = excelService.ReadPlcTagsFromExcel(excelFilePath);
            var tagsByPlc = tagRows
                .Where(t => !string.IsNullOrWhiteSpace(t.PlcDeviceName) && !string.IsNullOrWhiteSpace(t.TagName))
                .GroupBy(t => t.PlcDeviceName.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (var group in tagsByPlc)
            {
                Device targetDevice = FindMatchingDevice(projectDevicesByName, group.Key);
                if (targetDevice == null)
                    continue;
            }

            // 2. DataBlock'ları uygula
            List<DataBlockFieldModel> dbRows = excelService.ReadDataBlockFieldsFromExcel(excelFilePath);
            var dbByPlc = dbRows
                .Where(d => !string.IsNullOrWhiteSpace(d.PlcDeviceName) && !string.IsNullOrWhiteSpace(d.BlockName))
                .GroupBy(d => d.PlcDeviceName.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (var plcGroup in dbByPlc)
            {
                Device targetDevice = FindMatchingDevice(projectDevicesByName, plcGroup.Key);
                if (targetDevice == null)
                    continue;

                PlcSoftware plcSoftware = GetPlcSoftware(targetDevice);
                if (plcSoftware == null)
                    continue;

                var blocksInPlc = plcGroup.GroupBy(b => b.BlockName.Trim(), StringComparer.OrdinalIgnoreCase);
                foreach (var blockGroup in blocksInPlc)
                {
                    GlobalDB db = GetOrCreateGlobalDb(plcSoftware, blockGroup.Key);

                    if (db == null && !string.IsNullOrWhiteSpace(dbXmlTemplatePath) && File.Exists(dbXmlTemplatePath))
                    {
                        db = ImportGlobalDbFromXml(plcSoftware, blockGroup.Key, dbXmlTemplatePath);
                    }

                    if (db != null)
                    {
                        string firstComment = blockGroup
                            .Select(x => x.Comment)
                            .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c));

                        if (!string.IsNullOrWhiteSpace(firstComment))
                        {
                            SetMultilingualComment(db, firstComment.Trim());
                        }
                    }
                }
            }
        }

        public void EvaluatePlcTagRowsStatus(
    IEnumerable<PlcTagRowModel> tagRows,
    IDictionary<string, Device> projectDevicesByName)
        {
            if (tagRows == null) return;

            var softwareCache = new System.Collections.Generic.Dictionary<Device, PlcSoftware>();

            foreach (var row in tagRows)
            {
                if (row == null) continue;

                if (string.IsNullOrWhiteSpace(row.TagName))
                {
                    row.StatusText = "Eksik Satır";
                    continue;
                }

                Device targetDevice = FindMatchingDevice(projectDevicesByName, row.PlcDeviceName);
                if (targetDevice == null)
                {
                    row.StatusText = "Yeni Eklenecek (PLC Bekleniyor)";
                    continue;
                }

                PlcSoftware plcSoftware;
                if (!softwareCache.TryGetValue(targetDevice, out plcSoftware))
                {
                    plcSoftware = GetPlcSoftware(targetDevice);
                    softwareCache[targetDevice] = plcSoftware;
                }

                if (plcSoftware == null)
                {
                    row.StatusText = "PLC Yazılımı Yok";
                    continue;
                }

                if (plcSoftware.TagTableGroup == null)
                {
                    row.StatusText = "Tag Tablo Grubu Yok";
                    continue;
                }

                string tableName = string.IsNullOrWhiteSpace(row.TagTableName)
                    ? "Default tag table"
                    : row.TagTableName.Trim();

                PlcTagTable tagTable = FindTagTableRecursive(plcSoftware.TagTableGroup, tableName);
                if (tagTable == null)
                {
                    row.StatusText = "Yeni Eklenecek";
                    continue;
                }

                string cleanTagName = row.TagName.Trim();
                PlcTag existingTag = tagTable.Tags != null
                    ? tagTable.Tags.FirstOrDefault(t => string.Equals(t.Name, cleanTagName, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (existingTag == null)
                {
                    row.StatusText = "Yeni Eklenecek";
                    continue;
                }

                string desiredDataType = string.IsNullOrWhiteSpace(row.DataType) ? "Bool" : row.DataType.Trim();
                string desiredAddress = row.LogicalAddress != null ? row.LogicalAddress.Trim() : string.Empty;
                string currentAddress = existingTag.LogicalAddress != null ? existingTag.LogicalAddress.Trim() : string.Empty;

                bool dataTypeChanged = !string.Equals(existingTag.DataTypeName, desiredDataType, StringComparison.OrdinalIgnoreCase);
                bool addressChanged = !string.IsNullOrWhiteSpace(desiredAddress) &&
                                      !string.Equals(currentAddress, desiredAddress, StringComparison.OrdinalIgnoreCase);

                row.StatusText = (dataTypeChanged || addressChanged) ? "Güncellenecek" : "Değişiklik Yok";
            }
        }

        public void EvaluateDataBlockRowsStatus(
            IEnumerable<DataBlockFieldModel> dbRows,
            IDictionary<string, Device> projectDevicesByName)
        {
            if (dbRows == null) return;

            var softwareCache = new System.Collections.Generic.Dictionary<Device, PlcSoftware>();

            foreach (var row in dbRows)
            {
                if (row == null) continue;

                if (string.IsNullOrWhiteSpace(row.BlockName) && string.IsNullOrWhiteSpace(row.FieldName))
                {
                    row.StatusText = "Eksik Satır";
                    continue;
                }

                Device targetDevice = FindMatchingDevice(projectDevicesByName, row.PlcDeviceName);
                if (targetDevice == null)
                {
                    row.StatusText = "Yeni Eklenecek (PLC Bekleniyor)";
                    continue;
                }

                PlcSoftware plcSoftware;
                if (!softwareCache.TryGetValue(targetDevice, out plcSoftware))
                {
                    plcSoftware = GetPlcSoftware(targetDevice);
                    softwareCache[targetDevice] = plcSoftware;
                }

                if (plcSoftware == null)
                {
                    row.StatusText = "PLC Yazılımı Yok";
                    continue;
                }

                if (plcSoftware.TagTableGroup == null)
                {
                    row.StatusText = "Blok Grubu Yok";
                    continue;
                }

                string blockName = string.IsNullOrWhiteSpace(row.BlockName)
                    ? "DB_Process"
                    : row.BlockName.Trim();

                GlobalDB existingDb = FindGlobalDbRecursive(plcSoftware.BlockGroup, blockName);
                row.StatusText = existingDb == null ? "Yeni Eklenecek" : "Blok Mevcut";
            }
        }

        private PlcTagTable FindTagTableRecursive(PlcTagTableGroup group, string tableName)
{
    if (group == null || string.IsNullOrWhiteSpace(tableName))
        return null;

    if (group.TagTables != null)
    {
        PlcTagTable direct = group.TagTables
            .FirstOrDefault(t => string.Equals(t.Name, tableName, StringComparison.OrdinalIgnoreCase));
        if (direct != null)
            return direct;
    }

    if (group.Groups != null)
    {
        foreach (PlcTagTableGroup subGroup in group.Groups)
        {
            PlcTagTable found = FindTagTableRecursive(subGroup, tableName);
            if (found != null)
                return found;
        }
    }

    return null;
}

private GlobalDB FindGlobalDbRecursive(PlcBlockGroup group, string blockName)
{
    if (group == null || string.IsNullOrWhiteSpace(blockName))
        return null;

    if (group.Blocks != null)
    {
        GlobalDB directDb = group.Blocks
            .OfType<GlobalDB>()
            .FirstOrDefault(b => string.Equals(b.Name, blockName, StringComparison.OrdinalIgnoreCase));
        if (directDb != null)
            return directDb;
    }

    if (group.Groups != null)
    {
        foreach (PlcBlockGroup subGroup in group.Groups)
        {
            GlobalDB found = FindGlobalDbRecursive(subGroup, blockName);
            if (found != null)
                return found;
        }
    }

    return null;
}

        public string GetProjectPlcSoftwareSummary()
        {
            if (CurrentProject == null || CurrentProject.Devices == null)
                return "Açık proje veya cihaz bulunamadı.";

            var sb = new System.Text.StringBuilder();

            foreach (Device dev in CurrentProject.Devices)
            {
                if (dev == null) continue;
                sb.AppendLine($"=== Device.Name: '{dev.Name}' ===");

                PlcSoftware plc = GetPlcSoftware(dev);
                if (plc == null)
                {
                    sb.AppendLine("  [PlcSoftware bulunamadı]");
                    continue;
                }

                sb.AppendLine("  [Tag Tables & Tags]");
                foreach (PlcTagTable table in plc.TagTableGroup.TagTables)
                {
                    sb.AppendLine($"    Table: '{table.Name}' (Tag sayısı: {table.Tags.Count})");
                    foreach (PlcTag tag in table.Tags)
                    {
                        sb.AppendLine($"      - Tag: '{tag.Name}' | Type: '{tag.DataTypeName}' | Addr: '{tag.LogicalAddress}'");
                    }
                }

                sb.AppendLine("  [Blocks]");
                foreach (PlcBlock block in plc.BlockGroup.Blocks)
                {
                    string kind = block is GlobalDB ? "GlobalDB" : block.GetType().Name;
                    sb.AppendLine($"    Block: '{block.Name}' ({kind})");
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }

    }
}
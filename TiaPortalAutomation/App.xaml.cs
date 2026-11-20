using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;

namespace TiaPortalAutomation
{
    public partial class App : Application
    {
        private const string TiaNet48ApiPath = @"C:\Program Files\Siemens\Automation\Portal V21\PublicAPI\V21\net48";
        private const string TiaBinApiPath = @"C:\Program Files\Siemens\Automation\Portal V21\bin\PublicAPI";
        private const string TiaBinClientApiPath = @"C:\Program Files\Siemens\Automation\Portal V21\bin\PublicAPI\Client";

        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            base.OnStartup(e);
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            if (string.IsNullOrWhiteSpace(args.Name))
                return null;

            AssemblyName assemblyName;
            try
            {
                assemblyName = new AssemblyName(args.Name);
            }
            catch
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(assemblyName.Name) ||
                !assemblyName.Name.StartsWith("Siemens.Engineering", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            // Zaten yüklenmiş aynı isimli assembly varsa ikinci bir kopya yükleme
            Assembly alreadyLoaded = AppDomain.CurrentDomain
                .GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase));

            if (alreadyLoaded != null)
                return alreadyLoaded;

            string[] candidateDirectories =
            {
                TiaNet48ApiPath,
                TiaBinApiPath,
                TiaBinClientApiPath
            };

            foreach (string directory in candidateDirectories)
            {
                if (!Directory.Exists(directory))
                    continue;

                string dllPath = Path.Combine(directory, assemblyName.Name + ".dll");
                if (File.Exists(dllPath))
                {
                    return Assembly.LoadFrom(dllPath);
                }
            }

            return null;
        }
    }
}
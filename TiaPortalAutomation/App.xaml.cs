using System;
using System.IO;
using System.Reflection;
using System.Windows;

namespace TiaPortalAutomation
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            base.OnStartup(e);
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            var assemblyName = new AssemblyName(args.Name);

            // Yalnızca Siemens.Engineering ile başlayan assembly'leri yakala
            if (!assemblyName.Name.StartsWith("Siemens.Engineering", StringComparison.OrdinalIgnoreCase))
                return null;

            // TIA Portal V21 PublicAPI dizini
            string tiaApiPath = @"C:\Program Files\Siemens\Automation\Portal V21\PublicAPI\V21\net48";
            string dllPath = Path.Combine(tiaApiPath, $"{assemblyName.Name}.dll");

            if (File.Exists(dllPath))
            {
                return Assembly.LoadFrom(dllPath);
            }

            return null;
        }
    }
}
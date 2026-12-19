// What Windows shows under the exe's Properties > Details.
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Controller Battery")]
[assembly: AssemblyDescription("Shows the battery and charging state of game controllers")]
[assembly: AssemblyProduct("Controller Battery")]
[assembly: AssemblyCompany("Adrin Paudel")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Adrin Paudel. MIT licence.")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]
[assembly: AssemblyInformationalVersion("1.0.2")]

// Load Windows DLLs from System32 only, never from the folder the exe was downloaded to.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

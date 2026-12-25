using System.Reflection;
using System.Runtime.Versioning;

[assembly: TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyCompany("NGA Fleet Command")]
[assembly: AssemblyProduct("NGA Fleet Tracker")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: AssemblyFileVersion("2.2.0.0")]
[assembly: AssemblyInformationalVersion("2.2.0")]
#if SETUP
[assembly: AssemblyTitle("NGA Fleet Tracker Setup")]
#else
[assembly: AssemblyTitle("NGA Fleet Tracker")]
#endif

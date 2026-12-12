// Native AOT library compatibility check. The project references every library that claims IsAotCompatible and
// roots each one with TrimmerRootAssembly, so the publish analyses all of their code and dependencies. The analysis
// output of `dotnet publish` is the gate (see readme.md); running the binary only shows that it starts and exits 0.

Console.WriteLine("ISynergy.Framework.AotCompatibility: native binary started.");
Console.WriteLine("Analysis is performed at publish time; see readme.md for the warning gate.");
return 0;

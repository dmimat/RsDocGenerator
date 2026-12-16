# Documentation generators

This repository contains two tools that generate Writerside documentation for ReSharper and ReSharper in VS Code. They write topics, reusable snippets, and reference catalogs into a separate documentation checkout.

## Projects

| Project | Runs as | Input | Output |
| --- | --- | --- | --- |
| [RsDocGenerator](RsDocGenerator/README.md) | A ReSharper extension in Visual Studio | Features and metadata from the running ReSharper instance | Reference topics for inspections, code annotations, templates, shortcuts, settings-page paths, and EditorConfig properties, plus feature catalogs |
| [VscodeGenerator](VscodeGenerator/README.md) | A .NET console application | The VS Code extension's `package.json` and optional `package.nls.json` from `ultimate` | `VsCode_Settings.topic`, the ReSharper settings reference for VS Code |

[RsDocGenerator.sln](RsDocGenerator.sln) contains both projects. `VscodeGenerator` references `RsDocGenerator` to reuse its XML and topic helpers.

## Requirements

- Windows and MSBuild with .NET Framework 4.7.2 targeting support for the ReSharper extension. The console project also builds this extension project through its project reference.
- A .NET 9 SDK or newer for packaging and the console project. Running the console application requires a compatible .NET 9 runtime.
- Access to the NuGet dependencies. Check the local assembly paths in `RsDocGenerator/RsDocGenerator.csproj` before building on a new machine.
- A checkout of the documentation repository: `ssh://git@git.jetbrains.team/products-documentation/jetbrains-desktop-products.git`.

For `RsDocGenerator`, install a ReSharper version compatible with the project's SDK dependency. For `VscodeGenerator`, also check out `ultimate` to read `dotnet/VsCode/src/VsCode.Frontend/package.json`.

## Generate ReSharper reference content

From a Visual Studio Developer PowerShell at the repository root:

```powershell
msbuild .\RsDocGenerator\RsDocGenerator.csproj /restore /p:Configuration=Debug
```

The build writes the assembly to `RsDocGenerator/bin/Debug` and the extension package to `RsDocGenerator/bin/Debug/packages`.

1. Install the package through **ReSharper | Extension Manager**.
2. In ReSharper options, open **Tools | Documentation Generator** and set **Dotnet docs root folder** to the documentation checkout's `dotnet` directory.
3. Open a solution, then use **ReSharper | Generate content for documentation** to run an exporter or **Update All Generated Topics**.

Most topics go into `dotnet/topics/ReSharper/Generated`; catalogs go into `dotnet/nonProject`. The loaded ReSharper version and components determine which features are exported.

See the [RsDocGenerator README](RsDocGenerator/README.md) for package versions, installation, output directories, available exporters, and current limitations.

## Generate the VS Code settings reference

Set these paths in [VscodeGenerator/appsettings.json](VscodeGenerator/appsettings.json):

| Key | Path |
| --- | --- |
| `SettingsFile` | `dotnet/VsCode/src/VsCode.Frontend/package.json` in the `ultimate` checkout |
| `DocFolder` | `vscode-plugins/topics/generated` in the documentation checkout |

From the repository root, run:

```powershell
dotnet run --project .\VscodeGenerator\VscodeGenerator.csproj
```

The program creates `DocFolder` if needed and overwrites `VsCode_Settings.topic`.

See the [VscodeGenerator README](VscodeGenerator/README.md) for configuration loading, localization, supported settings schemas, and snippet references.

## Review generated content

Review the changes in the documentation checkout after each run. Keep hand-written additions in the static topics and snippets used by the generators, because later runs overwrite generated files.

Add new topics to the appropriate Writerside trees. EditorConfig topics are registered in `dotnet/sc.tree`. Follow the documentation repository's instructions to validate, preview, and publish the result.

Commit generator code, project files, packaging scripts, and documentation in this repository. Build outputs, extension packages, package counters, diagnostic logs, and local migration backups are ignored. The generators write local documentation sources; they do not commit or publish them.

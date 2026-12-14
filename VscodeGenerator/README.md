# VscodeGenerator

VscodeGenerator automatically updates the [ReSharper settings in VS Code documentation page](https://www.jetbrains.com/help/resharper-vscode/VsCode_Settings.html) from the project sources. It reads the VS Code extension's `package.json` in the `ultimate` repository and generates the corresponding Writerside topic in the documentation repository.

## Requirements

- .NET 9 SDK.
- A local checkout of the `ultimate` repository, which contains the settings source at `dotnet/VsCode/src/VsCode.Frontend/package.json`.
- A local checkout of the documentation repository: `ssh://git@git.jetbrains.team/products-documentation/jetbrains-desktop-products.git`.

The project references `../RsDocGenerator/RsDocGenerator.csproj` for shared documentation helpers, so keep it within this repository when building or running it.

## Configuration

Before running the program, check out both repositories and update the corresponding paths in this project's `appsettings.json` to match your local checkouts. For example:

```json
{
  "SettingsFile": "C:\\Projects\\ultimate\\dotnet\\VsCode\\src\\VsCode.Frontend\\package.json",
  "DocFolder": "C:\\DocSource\\jetbrains-desktop-products\\help-sources-wrs\\vscode-plugins\\topics\\generated"
}
```

| Key | Meaning |
| --- | --- |
| `SettingsFile` | Path to `dotnet/VsCode/src/VsCode.Frontend/package.json` in your `ultimate` checkout. |
| `DocFolder` | Path to the VS Code documentation's `topics/generated` folder in your documentation checkout. Created if it does not exist. |

Use absolute paths to make execution independent of the working directory. If `package.nls.json` exists next to the manifest, the generator loads its string values to resolve `%key%` placeholders in configuration titles and setting descriptions. Unresolved placeholders are preserved.

The build copies `appsettings.json` to the output directory. At runtime, the generator reads that copy, falling back to `appsettings.json` in the current working directory if the output copy is missing. Command-line arguments are currently unused.

## Run

Run the `static void Main(string[] args)` entry point in `Program.cs` from your IDE. Make sure both repositories are checked out and `appsettings.json` points to them before starting the program.

You can also invoke the same entry point from the repository root:

```powershell
dotnet run --project .\VscodeGenerator\VscodeGenerator.csproj
```

Or, from the `VscodeGenerator` directory:

```powershell
dotnet run
```

Run the generator again after updating the extension manifest or its localization strings. Each run overwrites `VsCode_Settings.topic` in `DocFolder`; edit the source manifest or documentation snippets to make changes that survive regeneration.

Review the generated topic's diff in the documentation repository. Running this program updates the local documentation source; publishing the documentation page is handled by the documentation repository's workflow.

## Generated documentation

The output is a Writerside XML topic titled **ReSharper settings in VS Code**, with the ID `VsCode_Settings`.

- Each configuration object becomes a chapter, using its title or `Settings` as a fallback.
- Settings become rows in a **Name / Description** table, in manifest order.
- Display names use the last segment of the setting ID, split into capitalized words. For example, `resharper.solutionExplorer.trackActiveItem` becomes **Track Active Item**.
- Setting names link to `vscode://settings/<setting-id>`.
- Descriptions use `description` when available, otherwise `markdownDescription`.
- Backticked references such as `` `#resharper.solutionExplorer.trackActiveItem#` `` become settings links.

The topic includes an optional introduction snippet from `GEN.topic` with the ID `VsCode_Settings_start`. Each setting's description also includes an optional snippet from `GEN.topic`, using the setting ID normalized by the shared documentation helpers. These snippets allow additional documentation to live outside the generated file.

## Supported input and limitations

`contributes.configuration` can be an object or an array of objects. The generator reads each object's `properties` and direct `allOf` entries containing `properties`.

It does not recursively resolve schemas or `$ref` references, or generate columns for types, defaults, or allowed values. General Markdown formatting in descriptions is emitted as text; only the special settings-reference syntax above is converted to links.

Missing input files, invalid JSON, or missing `contributes.configuration` cause the run to fail. Errors during topic generation or saving are written to standard error and rethrown.

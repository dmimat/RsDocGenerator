# RsDocGenerator

RsDocGenerator is the source code for a ReSharper extension that helps update multiple reference topics in ReSharper documentation from ReSharper sources. It extracts feature metadata exposed by the running ReSharper instance and writes Writerside topics, reusable snippets, and XML catalogs into a local documentation checkout.

Generation runs through ReSharper actions. This project builds a class library, with no standalone `Main` entry point. The version and components loaded in the host ReSharper instance determine the available features and generated content.

For an overview of both generators, see the [repository README](../README.md).

## Prerequisites

- Windows with a compatible ReSharper installation and a way to load the extension into it.
- MSBuild with .NET Framework 4.7.2 targeting support.
- .NET 9 SDK or newer for NuGet packaging.
- Access to the project's NuGet dependencies. The current project references `JetBrains.ReSharper.SDK` version `2026.3.0-eap08`.
- A local checkout of the documentation repository: `ssh://git@git.jetbrains.team/products-documentation/jetbrains-desktop-products.git`.

The project also contains explicit assembly references with local `HintPath` values, including paths into a user-specific NuGet cache and an older SDK package directory. Check these references on your machine before building; package restore alone may not resolve them.

From a Visual Studio Developer PowerShell at the repository root, build this project with:

```powershell
msbuild .\RsDocGenerator\RsDocGenerator.csproj /restore /p:Configuration=Debug
```

The assembly is written to `RsDocGenerator/bin/Debug`. A successful build also creates the extension package in `RsDocGenerator/bin/Debug/packages` (or the corresponding Release directory).

## Package and install

1. Build the project. Packaging runs automatically after a successful build.
2. Locate `JetBrains.RsDocGenerator.<version>.nupkg` in `bin/<configuration>/packages`.
3. In ReSharper, open **ReSharper | Extension Manager** and install the package.

The package ID is `JetBrains.RsDocGenerator`, and the package contains `DotFiles/RsDocGenerator.dll`.

`build/Pack-Extension.ps1` reads the restored `obj/project.assets.json`: the package version uses the resolved ReSharper SDK version without its prerelease suffix, followed by a persistent local counter. For the current SDK, successive packages are `2026.3.0.1`, `2026.3.0.2`, and so on. The Wave dependency comes directly from the resolved `Wave` package, currently `263.0.0`.

The counter is stored in `build/.package-counter`, ignored by Git and shared across Debug and Release builds. It advances only after successful packaging and survives cleaning build outputs. A fresh checkout starts at 1; keep the counter file when you need to continue the existing sequence. Simultaneous automatic packaging attempts fail if another build holds the counter file. An explicit `ExtensionPackageVersion` bypasses the counter and leaves it unchanged.

Override these defaults when needed:

```powershell
msbuild .\RsDocGenerator\RsDocGenerator.csproj /restore /p:ExtensionPackageVersion=2026.3.1 /p:WaveVersion=263.3.0
```

Use `/p:GenerateExtensionPackage=false` to build only the assembly. Packaging uses the .NET SDK's NuGet pack support and does not require a separate `nuget.exe` installation. After changing the extension code, rebuild and install the updated package before generating documentation.

## Configure the output

In ReSharper options, open **Tools | Documentation Generator** and configure:

| Setting | Purpose |
| --- | --- |
| **Dotnet docs root folder** | Documentation source root containing `topics` and `nonProject`. Select this directory within your documentation checkout, rather than the repository root unless they are the same directory. |

If a required path has not been configured, an export action opens a folder chooser and stores the selected path in ReSharper settings.

The exporters expect the existing documentation directory structure. In particular, ensure these directories exist under the configured root:

```text
<dotnet-docs-root>/
  keymap.xml
  nonProject/
  topics/
    ReSharper/
      Generated/
        CodeInspectionIndex/
        CodeTemplates/
```

`keymap.xml` is a generated file. Most generated topics go into `topics/ReSharper/Generated`; auxiliary catalogs go into `nonProject`. Additional exporters may require further subdirectories.

## Update documentation

1. Install the extension package in the ReSharper version whose features you want to document.
2. Configure the documentation paths.
3. Open a solution before running **Export EditorConfig Styles** or **Update All Generated Topics**.
4. Open **ReSharper | Generate content for documentation**.
5. Run an individual exporter or **Update All Generated Topics**.
6. Review the changes in the documentation checkout, then validate and publish them through the documentation workflow.

Generation writes local files directly. It does not commit changes or publish the documentation website. Generated topics are overwritten on subsequent runs; keep hand-written explanations in the static topics and snippets referenced by the generated content.

When generation adds topic files, register them in the appropriate documentation trees. For EditorConfig topics, check `dotnet/sc.tree` and preserve the existing language groups and product filters.

## Exported content

Paths below are relative to the configured documentation root. `Generated` means `topics/ReSharper/Generated`.

| Action | Content and main output |
| --- | --- |
| **Export Actions and Shortcuts** | Action IDs, keyboard shortcuts, menu paths, and access instructions. Writes `keymap.xml`, `Generated/Menupath_by_ID.topic`, and `Generated/AccessIntro_by_ID.topic`. |
| **Export Options Pages** | Reusable settings-page paths in `Generated/Options_Page_Paths.topic`. |
| **Update ReSharper Feature Catalog (RsFeatureCatalog.xml)** | Tracks discovered inspections, context actions, quick-fixes, and scope support by product version in `nonProject/RsFeatureCatalog.xml`; also writes `nonProject/FeaturesByTags.xml` and `Generated/New_Inspection_Chunks.topic`. |
| **Export Templates** | Predefined live, surround, and file templates, with summary and language-specific topics under `Generated/CodeTemplates`. |
| **Export Postfix Templates** | Reusable postfix-template content in `Generated/CodeTemplates/Postfix_Templates_Generated.topic`. |
| **Export Template Macros** | Template macro reference in `Generated/CodeTemplates/Template_Macros.topic`. |
| **Export Code Inspection Index** | Language-specific inspection references and snippets under `Generated/CodeInspectionIndex`, plus `Generated/Solution_Wide_Inspections_Generated.topic`. |
| **Export items supporting Fix in Scope** | Reusable scope-support lists in `Generated/Fix_in_Scope_Chunks.topic`. |
| **Export Code Annotations** | Annotation attributes, helper types, members, and examples in `Generated/Reference__Code_Annotation_Attributes.topic`. Reads the annotation source bundled with the running ReSharper instance. |
| **Export EditorConfig Styles** | Code-style property references, examples, the property index, and generalized properties in `Generated/EditorConfig`. Requires an open solution and creates the output directory if needed. |

### What Update All runs

`RsDocUpdateAll` runs shortcuts, options-page paths, the options-content dump, feature-catalog updates, templates, postfix templates, macros, inspection indexes, fix-in-scope lists, code annotations, and EditorConfig properties, in that order. Open a solution before running it so that EditorConfig export can run.

It does **not** run every exporter in the project. The separate code-inspection XML exporter is not included.

### Additional and incomplete exporters

- **Export Code Inspections** is a separate XML export with its own destination chooser.
- **Export Clang Options** is a stub that currently writes no documentation.
- The options-content dump called by Update All currently writes an empty `Options` element to `nonProject/RsOptions.xml`: its options-page traversal is commented out.
- Visual Studio feature discovery is commented out in the catalog update. The action still opens and saves `nonProject/VsFeatureCatalog.xml`.

## How the logic is organized

| Source | Responsibility |
| --- | --- |
| `RsDocGeneratorActionGroup.cs` | Registers the documentation-generation submenu. |
| `RsDocOptionsPage.cs`, `GeneralHelpers.cs` | Persist output paths, prompt for missing paths, identify the host version, and provide shared naming and language helpers. |
| `RsDocExportBase.cs` | Common action flow: resolve the output root, generate content, and show a completion dialog. |
| `RsDocUpdateAll.cs` | Calls the exporters included in the bulk update. |
| `RsDocExport*.cs` | Extract and format each kind of reference content. |
| `FeatureDigger.cs`, `FeatureCatalog.cs`, `RsFeature.cs` | Discover features from ReSharper services and type metadata and organize them by kind and language. |
| `FeatureKeeper.cs`, `TagKeeper.cs` | Maintain versioned feature history and tag-based catalogs. |
| `CodeInspectionHelpers.cs` | Inspection links and related metadata. |
| `EditorConfigXdoc.cs` | Builds EditorConfig reference topics and examples. |
| `CodeAnnotationsDocumentation.cs`, `CodeAnnotationsTopic.cs` | Parse the bundled annotation source with ReSharper's C# parser and convert its XML documentation comments directly into Writerside content. |
| `HelpTopic.cs`, `XmlHelpers.cs` | Construct Writerside XML, snippets, includes, tables, links, and code blocks. |

Feature history is incremental rather than a complete replacement on every run. `FeatureKeeper` compares IDs with previous entries, records newly discovered features under the host's marketing version, and skips language/kind sections already present for that version. Review existing catalog entries when regenerating within the same product version.

Generated topics depend on the surrounding documentation project: static snippets, variables, product filters, and linked topics supply content that the extension does not generate. Validate the result in that documentation project after updating it.

## Code annotation generation

**Export Code Annotations** requires no open solution. It uses the same source API as ReSharper's **Copy C# implementation to clipboard** command. It does not use a separately selected NuGet package, compile a temporary project, or run `Annotations.xsl`. The XML conversion uses the shared `HelpTopic` and `XmlHelpers` infrastructure.

The exporter preserves the topic ID, attribute anchors, and nullable `AC.topic` includes for hand-written additions. It includes documented types and members, groups attributes separately from helper types, and retains code examples and references. Unsupported XML documentation elements cause generation to fail before the existing topic is overwritten.

After building the extension, run the conversion checks from the repository root in a fresh PowerShell process:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\CodeAnnotations.Tests.ps1
```

The checks cover a source fixture and the annotation source available through the restored SDK and the project's annotation reference. They do not require a running IDE. The optional `-ExistingTopic <path>` argument also checks that the generated content preserves every chapter anchor in an existing reference topic. Test output is written under `RsDocGenerator/obj/CodeAnnotationsTests`.

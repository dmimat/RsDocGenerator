param(
    [string] $Configuration = 'Debug',
    [string] $ExistingTopic
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$projectDirectory = Join-Path $projectRoot 'RsDocGenerator'
$assets = Get-Content (Join-Path $projectDirectory 'obj\project.assets.json') -Raw | ConvertFrom-Json
$packageRoot = @($assets.packageFolders.PSObject.Properties.Name)[0]
$assemblyPaths = @{}
foreach ($library in $assets.libraries.PSObject.Properties) {
    foreach ($file in $library.Value.files) {
        if ($file -like '*.dll') {
            $assemblyPaths[[IO.Path]::GetFileNameWithoutExtension($file)] = Join-Path $packageRoot ($library.Value.path + '/' + $file)
        }
    }
}
# Honor the same explicit annotation reference as the extension project.
[xml] $project = Get-Content (Join-Path $projectDirectory 'RsDocGenerator.csproj')
$annotationReference = $project.Project.ItemGroup.Reference | Where-Object { $_.Include -eq 'JetBrains.Annotations' }
if ($annotationReference.HintPath) {
    $annotationPath = [IO.Path]::GetFullPath((Join-Path $projectDirectory $annotationReference.HintPath))
    if (Test-Path -LiteralPath $annotationPath) { $assemblyPaths['JetBrains.Annotations'] = $annotationPath }
}
$resolver = [ResolveEventHandler] {
    param($sender, $eventArgs)
    $name = [Reflection.AssemblyName]::new($eventArgs.Name).Name
    if ($assemblyPaths.ContainsKey($name)) { return [Reflection.Assembly]::LoadFrom($assemblyPaths[$name]) }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

try {
    $generator = [Reflection.Assembly]::LoadFrom((Join-Path $projectDirectory "bin\$Configuration\RsDocGenerator.dll"))
    $csharp = [Reflection.Assembly]::LoadFrom($assemblyPaths['JetBrains.ReSharper.Psi.CSharp'])
    $psi = [Reflection.Assembly]::LoadFrom($assemblyPaths['JetBrains.ReSharper.Psi'])
    $readerType = $generator.GetType('RsDocGenerator.CodeAnnotationsDocumentation', $true)
    $builderType = $generator.GetType('RsDocGenerator.CodeAnnotationsTopic', $true)
    $topicType = $generator.GetType('RsDocGenerator.HelpTopic', $true)
    $testOutput = Join-Path $projectDirectory 'obj\CodeAnnotationsTests'
    New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
    $script:checks = 0

    function Assert-True([bool] $condition, [string] $message) {
        if (!$condition) { throw $message }
        $script:checks++
    }

    function Assert-Throws([scriptblock] $action, [string] $message) {
        $thrown = $false
        try { & $action | Out-Null } catch { $thrown = $true }
        Assert-True $thrown $message
    }

    function Read-Documentation([string] $source) {
        $lexerType = $csharp.GetType('JetBrains.ReSharper.Psi.CSharp.Parsing.CSharpLexer', $true)
        $bufferType = $lexerType.GetConstructors()[0].GetParameters()[0].ParameterType.Assembly.GetType('JetBrains.Text.StringBuffer', $true)
        $buffer = $bufferType.GetConstructors()[0].Invoke(@($source))
        $lexer = $lexerType.GetConstructors()[0].Invoke(@($buffer))
        $cachingLexer = $psi.GetType('JetBrains.ReSharper.Psi.Parsing.LexerExtensions', $true).GetMethod('ToCachingLexer').Invoke($null, @($lexer))
        # The public parser factory needs a running ReSharper shell. Construct its
        # internal parser in this test process to exercise the same syntax tree reader.
        $parserType = $csharp.GetType('JetBrains.ReSharper.Psi.CSharp.Parsing.CSharpParser', $true)
        $intern = [Activator]::CreateInstance($psi.GetType('JetBrains.ReSharper.Psi.Util.CommonIdentifierIntern', $true))
        $defines = [Array]::CreateInstance($psi.GetType('JetBrains.ReSharper.Psi.PreProcessingDirective', $true), 0)
        $level = [Enum]::Parse($csharp.GetType('JetBrains.ReSharper.Psi.CSharp.CSharpLanguageLevel', $true), 'Latest')
        $parser = $parserType.GetConstructors()[0].Invoke(@($cachingLexer, $defines, $intern, $level))
        $file = $parserType.GetMethod('ParseFile').Invoke($parser, @())
        return $readerType.GetMethod('Read', [Reflection.BindingFlags]'Static,NonPublic').Invoke($null, @($file))
    }

    function New-Topic([System.Xml.Linq.XElement] $documentation) {
        $topic = $topicType.GetConstructors()[0].Invoke(@(
            'Reference__Code_Annotation_Attributes', 'Code annotation attributes', [string]$testOutput, $false))
        $builder = $builderType.GetConstructors()[0].Invoke(@($documentation))
        $builderType.GetMethod('AddTo').Invoke($builder, @($topic)) | Out-Null
        return $topic
    }

    function Assert-Structure([System.Xml.Linq.XElement] $root) {
        $ids = @($root.Descendants() | Where-Object { $_.Attribute('id') } | ForEach-Object { $_.Attribute('id').Value })
        Assert-True (@($ids | Select-Object -Unique).Count -eq $ids.Count) 'Duplicate anchors.'
        foreach ($link in $root.Descendants('a')) {
            if ($link.Attribute('anchor')) {
                Assert-True ($ids -contains $link.Attribute('anchor').Value) ('Unresolved anchor: ' + $link.Attribute('anchor').Value)
            }
        }
        Assert-True (@($root.Descendants('p') | Where-Object { @($_.Ancestors('p')).Count -gt 0 }).Count -eq 0) 'Nested paragraphs.'
        Assert-True (@($root.Descendants('p') | Where-Object { @($_.Elements('list')).Count -gt 0 -or @($_.Elements('code-block')).Count -gt 0 }).Count -eq 0) 'Block content inside paragraphs.'
        Assert-True (@($root.Descendants('code-block') | Where-Object { $_.Attribute('ignore-vars').Value -ne 'true' }).Count -eq 0) 'Code variables are not protected.'
    }

    $fixture = [string](Get-Content (Join-Path $PSScriptRoot 'fixtures\CodeAnnotations.cs') -Raw)
    $documentation = Read-Documentation $fixture
    $topic = New-Topic $documentation
    $root = $topic.GetRoot()
    Assert-Structure $root
    $attributes = $root.Elements('chapter') | Where-Object { $_.Attribute('title').Value -eq 'Annotation attributes' }
    $helpers = $root.Elements('chapter') | Where-Object { $_.Attribute('title').Value -eq 'Helper types' }
    Assert-True (@($attributes.Elements('chapter')).Count -eq 2) 'Attribute grouping or undocumented type filtering failed.'
    Assert-True (@($helpers.Elements('chapter')).Count -eq 1) 'Helper type grouping failed.'
    $sample = $attributes.Elements('chapter') | Where-Object { $_.Attribute('id').Value -eq 'SampleAttribute' }
    $extended = $attributes.Elements('chapter') | Where-Object { $_.Attribute('id').Value -eq 'ExtendedSampleAttribute' }
    Assert-True (!$sample.Value.Contains('The second member.')) 'A member leaked into an overlapping type.'
    Assert-True (!$extended.Value.Contains('The first member.')) 'A member leaked into an overlapping type.'
    Assert-True ($sample.Value.Contains('SampleAttribute(string)')) 'Constructor signature was lost.'
    Assert-True ($sample.Value.Contains('value: The value to mark.')) 'Parameter documentation was lost.'
    Assert-True (@($root.Descendants('list') | Where-Object { $_.Attribute('type') -and $_.Attribute('type').Value -eq 'decimal' }).Count -eq 1) 'Numbered list conversion failed.'
    Assert-True (@($root.Descendants('table')).Count -eq 1) 'Table conversion failed.'
    Assert-True (@($root.Descendants('code') | Where-Object { $_.Value -eq 'UnknownType' }).Count -eq 1) 'Unknown reference text was lost.'
    Assert-True (@($root.Descendants('a') | Where-Object { $_.Attribute('href') -and $_.Attribute('href').Value -eq 'https://learn.microsoft.com/dotnet/api/system.idisposable' }).Count -eq 1) 'System reference conversion failed.'
    Assert-True (@($root.Descendants('a') | Where-Object { $_.Attribute('href') -and $_.Attribute('href').Value -eq 'https://learn.microsoft.com/dotnet/api/system.string.format' }).Count -eq 1) 'Primitive type reference conversion failed.'
    $code = @($root.Descendants('code-block'))[0].Value
    Assert-True ($code.StartsWith('if (value < 10)')) 'Code entities or indentation changed.'
    Assert-True ($code.Contains('  Console.WriteLine("%unchanged%");')) 'Code indentation or literal variables changed.'
    Assert-True (@($root.Descendants('include') | Where-Object { $_.Attribute('from').Value -eq 'AC.topic' -and $_.Attribute('nullable').Value -eq 'true' }).Count -eq 3) 'Static annotation includes changed.'
    Assert-Throws { Read-Documentation 'namespace JetBrains.Annotations { public class Empty {} }' } 'Empty documentation was accepted.'
    Assert-Throws { Read-Documentation ($fixture.Replace('<summary>', '<broken>')) } 'Malformed XML documentation was accepted.'
    Assert-Throws { New-Topic (Read-Documentation ($fixture.Replace('<summary>', '<unknown>').Replace('</summary>', '</unknown>'))) } 'Unsupported markup was silently discarded.'
    $topic.Save()
    $first = [IO.File]::ReadAllText((Join-Path $testOutput 'Reference__Code_Annotation_Attributes.topic'))
    (New-Topic $documentation).Save()
    Assert-True ($first -ceq [IO.File]::ReadAllText((Join-Path $testOutput 'Reference__Code_Annotation_Attributes.topic'))) 'Output is not deterministic.'

    $services = [Reflection.Assembly]::LoadFrom($assemblyPaths['JetBrains.ReSharper.Feature.Services'])
    $source = $services.GetType('JetBrains.ReSharper.Feature.Services.Util.ExternalAnnotationsImporter', $true).GetMethod('GetAnnotationsSource').Invoke($null, @($false))
    $bundled = Read-Documentation $source
    $bundledTopic = New-Topic $bundled
    $bundledRoot = $bundledTopic.GetRoot()
    Assert-Structure $bundledRoot
    $types = @($bundled.Elements('member') | Where-Object { $_.Attribute('name').Value.StartsWith('T:') })
    Assert-True ($types.Count -gt 0) 'The bundled annotation source is empty.'
    Assert-True (@($bundledRoot.Descendants('chapter') | Where-Object { $_.Attribute('id') }).Count -eq $types.Count) 'Some bundled annotation types were lost.'
    Assert-True (@($bundledRoot.Descendants('code-block')).Count -eq @($bundled.Descendants('code')).Count) 'Some bundled code examples were lost.'
    Assert-True (@($bundledRoot.Descendants('include') | Where-Object { $_.Attribute('from').Value -eq 'AC.topic' }).Count -eq $types.Count) 'Some bundled annotation includes were lost.'
    if ($ExistingTopic) {
        $settings = [System.Xml.XmlReaderSettings]::new()
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Ignore
        $settings.XmlResolver = $null
        $xmlReader = [System.Xml.XmlReader]::Create((Resolve-Path $ExistingTopic), $settings)
        try { $existing = [System.Xml.Linq.XDocument]::Load($xmlReader) } finally { $xmlReader.Dispose() }
        $ids = @($bundledRoot.Descendants('chapter') | Where-Object { $_.Attribute('id') } | ForEach-Object { $_.Attribute('id').Value })
        foreach ($chapter in $existing.Descendants('chapter')) {
            if ($chapter.Attribute('id')) { Assert-True ($ids -contains $chapter.Attribute('id').Value) ('Existing anchor lost: ' + $chapter.Attribute('id').Value) }
        }
    }
    $bundledTopic.Save()
    Write-Output "Passed $script:checks checks; converted $($types.Count) bundled types and $(@($bundled.Descendants('code')).Count) code examples."
    Write-Output "Generated topic: $testOutput\Reference__Code_Annotation_Attributes.topic"
} finally {
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolver)
}

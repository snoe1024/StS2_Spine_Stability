# Read metadata only. Never modifies a profile or loads a game assembly.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Run with PowerShell 7 or newer.' }
$release = Get-Content -Raw -LiteralPath (Join-Path $GameDir 'release_info.json') | ConvertFrom-Json
$linuxData = Join-Path $GameDir 'data_sts2_linuxbsd_x86_64'
if (Test-Path -LiteralPath (Join-Path $linuxData 'sts2.dll')) {
    $data = $linuxData
    $nativeFiles = 'SlayTheSpire2','libspine_godot.linux.template_release.x86_64.so'
} else {
    $data = Join-Path $GameDir 'data_sts2_windows_x86_64'
    $nativeFiles = 'SlayTheSpire2.exe','libspine_godot.windows.template_release.x86_64.dll'
}
$modules = [ordered]@{}
foreach ($name in 'sts2.dll','GodotSharp.dll','0Harmony.dll') {
    $path = Join-Path $data $name
    $stream = [IO.File]::OpenRead($path)
    try {
        $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            $md = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
            $modules[$name] = $md.GetGuid($md.GetModuleDefinition().Mvid).ToString()
        } finally { $pe.Dispose() }
    } finally { $stream.Dispose() }
}
$hashes = [ordered]@{}
foreach ($name in $nativeFiles) {
    $hashes[$name] = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $GameDir $name)).Hash
}
[ordered]@{ version = $release.version; commit = $release.commit; mvid = $modules; sha256 = $hashes } | ConvertTo-Json -Depth 4

param([switch]$Update) # -Update overwrites the expected files with the current output

$ErrorActionPreference = 'Stop'
$Configuration="Release"

# C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64
$env:PATH="C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64;c:\Windows\Microsoft.NET\Framework64\v4.0.30319\;$env:PATH"

$executables = [ordered]@{
	'net10.0' = "$Configuration\net10.0\win-x64\de4dot.exe"
	'net48' = "$Configuration\net48\de4dot.exe"
}
$script:failed = 0

function Run($name, [scriptblock]$command)
{
	$output = & $command 2>&1 | Out-String
	if ($LASTEXITCODE) { throw "$name failed with exit code $LASTEXITCODE`n$output" }
}

# Comment lines hold values that change on every run (MVID, image base) or with the ildasm version.
# The names of the dummy_ptr types are random GUIDs.
function Read-IL($path)
{
	@(Get-Content $path | ForEach-Object { $_.TrimEnd() -replace '\{[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\}', '{GUID}' } | Where-Object { $_ -and $_ -notmatch '^\s*//' })
}

function Test($item)
{
	# tests\samples\inlining\inline_static_method_new.il
	$base = [System.IO.Path]::GetFileNameWithoutExtension($item)
	$dir = Split-Path $item
	$expected = "$dir\$base.cleaned.il"

	foreach ($framework in $executables.Keys) {
		$out = "obj\$framework\$dir"
		mkdir -Force $out | Out-Null
		try {
			Run 'ilasm' { ilasm /DLL /QUIET "$item" "/OUTPUT=$out\$base.dll" }
			Run 'de4dot' { & $executables[$framework] "$out\$base.dll" -o "$out\$base.cleaned.dll" }
			Run 'ildasm' { ildasm /NOBAR "$out\$base.cleaned.dll" "/OUT=$out\$base.cleaned.il" }

			if ($Update) {
				Copy-Item "$out\$base.cleaned.il" $expected
				continue
			}
			$diff = @(Compare-Object (Read-IL $expected) (Read-IL "$out\$base.cleaned.il") -SyncWindow 5)
			if ($diff.Count) {
				throw "the output differs from $expected`n" + ($diff | ForEach-Object { "  $($_.SideIndicator) $($_.InputObject)" } | Out-String)
			}
			Write-Host "OK   $framework $base"
		}
		catch {
			$script:failed++
			Write-Host "FAIL $framework $base : $_"
		}
	}
}

Test("tests\samples\inlining\inline_static_method.il")
Test("tests\samples\inlining\inline_static_generic_method.il")
Test("tests\samples\inlining\inline_static_method_br_target.il")
Test("tests\samples\inlining\inline_static_method_new.il")
Test("tests\samples\inlining\inline_static_method_ldftn.il")

if ($script:failed) {
	Write-Host "$script:failed tests failed"
	exit 1
}
exit 0

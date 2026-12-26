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

# The program must print the same text before and after it's been cleaned
# $log: text that de4dot must print, and how many times
function TestBehavior($item, [string[]]$options, [hashtable]$log = @{})
{
	$base = [System.IO.Path]::GetFileNameWithoutExtension($item)
	foreach ($framework in $executables.Keys) {
		$out = "obj\$framework\behavior\$base"
		mkdir -Force "$out\cleaned" | Out-Null
		try {
			if ($item.EndsWith('.cs')) {
				Run 'csc' { csc /nologo /optimize+ /warn:0 "/out:$out\$base.exe" "$item" }
			}
			else {
				Run 'ilasm' { ilasm /EXE /QUIET "$item" "/OUTPUT=$out\$base.exe" }
			}
			$output = & $executables[$framework] -v "$out\$base.exe" @options -o "$out\cleaned\$base.exe" 2>&1 | Out-String
			if ($LASTEXITCODE -or $output -match '(?m)^\s*ERROR') { throw "de4dot failed`n" + (($output -split "`n") -match 'ERROR|WARNING' -join "`n") }
			foreach ($text in $log.Keys) {
				$count = [regex]::Matches($output, [regex]::Escape($text)).Count
				if ($count -ne $log[$text]) { throw "'$text' was printed $count times, expected $($log[$text])" }
			}
			$before = (& "$out\$base.exe" 2>&1 | Out-String)
			if ($LASTEXITCODE -or !$before) { throw "the original program failed`n$before" }
			$ErrorActionPreference = 'Continue'
			$after = (& "$out\cleaned\$base.exe" 2>&1 | Out-String)
			if ($before -cne $after) { throw "different output`n--- before`n$before--- after`n$after" }
			Write-Host "OK   $framework $base $options"
		}
		catch {
			$script:failed++
			Write-Host "FAIL $framework $base $options : $_"
		}
	}
}

foreach ($item in 'tests\behavior\proxies.cs', 'tests\behavior\same_names.il') {
	TestBehavior $item @()
	TestBehavior $item @('--keep-types')
}

# The modules that are written for one protector must not break the code of the protected program
$dir = 'tests\behavior\protectors'
TestBehavior "$dir\smartassembly.cs" @('-p', 'sa') @{ 'Removed Automated Error Reporting code' = 3 }
TestBehavior "$dir\smartassembly_pointer.il" @('-p', 'sa')
TestBehavior "$dir\agile.cs" @('-p', 'an') @{ 'Removed StackFrameHelper code' = 0 }
TestBehavior "$dir\agile_rethrow.cs" @('-p', 'an') @{ 'Removed StackFrameHelper code' = 1 }
TestBehavior "$dir\deepsea.cs" @('-p', 'ds')
TestBehavior "$dir\dotfuscator.il" @('-p', 'df')
TestBehavior "$dir\reactor.cs" @('-p', 'dr4')
TestBehavior "$dir\obfuscar.cs" @('-p', 'ob', '--strtyp', 'none')

if ($script:failed) {
	Write-Host "$script:failed tests failed"
	exit 1
}
exit 0

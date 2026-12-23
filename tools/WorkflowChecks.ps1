$ErrorActionPreference="Stop"
$testDir=Join-Path $env:TEMP ("TeamlyTests"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDir | Out-Null
$project=(Resolve-Path "$PSScriptRoot/../TEAMLY.Mvc.csproj").Path
@"
<Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="$project"/></ItemGroup></Project>
"@ | Set-Content -Path "$testDir/Checks.csproj" -Encoding utf8
Copy-Item "$PSScriptRoot/WorkflowChecks.cs.txt" "$testDir/Program.cs"
dotnet build "$testDir/Checks.csproj" -o "$testDir/out" -p:NuGetAudit=false -v:q
if ($LASTEXITCODE -eq 0) { dotnet "$testDir/out/Checks.dll" }
if ($LASTEXITCODE -ne 0) { throw "Workflow checks failed" }
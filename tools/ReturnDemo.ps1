$ErrorActionPreference="Stop"
$root=(Resolve-Path "$PSScriptRoot/..").Path
Set-Location -LiteralPath $root
$demo=Join-Path $env:TEMP "TeamlyReturnDemo"
New-Item -ItemType Directory -Path $demo -Force | Out-Null
@"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><ProjectReference Include="$root/TEAMLY.Mvc.csproj"/></ItemGroup>
</Project>
"@ | Set-Content "$demo/ReturnDemo.csproj" -Encoding utf8
Copy-Item "$PSScriptRoot/ReturnDemo.cs.txt" "$demo/Program.cs"
dotnet build "$demo/ReturnDemo.csproj" -o "$demo/out" -p:NuGetAudit=false -v:q
if ($LASTEXITCODE -ne 0) { throw "Demo build failed" }
dotnet "$demo/out/ReturnDemo.dll"

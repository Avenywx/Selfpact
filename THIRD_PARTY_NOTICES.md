# Third-party notices

Selfpact is licensed under the GNU General Public License v3.0 only (`GPL-3.0-only`); see [LICENSE](LICENSE).
The published executable bundles the components below. Their license texts are in [`licenses/`](licenses) and are
copied next to the executable by `publish.ps1`.

| Component | Copyright | Used for | License | Text |
|---|---|---|---|---|
| .NET runtime and WPF | .NET Foundation and Contributors | Runtime, user interface | MIT | [dotnet-runtime-MIT.txt](licenses/dotnet-runtime-MIT.txt) |
| Microsoft.Data.Sqlite | Microsoft Corporation | Usage database | MIT | [dotnet-runtime-MIT.txt](licenses/dotnet-runtime-MIT.txt) |
| System.Security.Cryptography.ProtectedData | Microsoft Corporation | Encrypting the API key with DPAPI | MIT | [dotnet-runtime-MIT.txt](licenses/dotnet-runtime-MIT.txt) |
| CommunityToolkit.Mvvm | .NET Foundation and Contributors | View-model helpers | MIT | [CommunityToolkit.Mvvm-MIT.md](licenses/CommunityToolkit.Mvvm-MIT.md) |
| SQLitePCLRaw | SourceGear, LLC (author: Eric Sink) | Native SQLite binaries | Apache-2.0 | [Apache-2.0.txt](licenses/Apache-2.0.txt) |
| SQLite | — | Database engine | Public domain | — |

Test-only dependencies: xUnit (Apache-2.0), xunit.runner.visualstudio (Apache-2.0), Microsoft.NET.Test.Sdk (MIT).
They are not part of the published executable.

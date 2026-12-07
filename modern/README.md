# NppDB for Notepad++ 8.x x64

Install with Notepad++ closed. Extract the NppDB directory from the binary ZIP into the plugins folder next to notepad++.exe. The resulting path is plugins/NppDB/NppDB.dll. Keep the managed directory and its x64 subdirectory beside the plugin as packaged. Use 64-bit Windows Notepad++ with .NET Framework 4.8 or 4.8.1.

Open Plugins > NppDB > Database Connect Manager. Register a SQLite or SQL Server connection. Use Open in the database context menu to create a linked SQL document. Select SELECT 1 AS plugin_test; and press F9. Expect one row containing 1.

## Build the x64 release

On Debian with Python 3, mono-devel, libgdiplus, gcc-mingw-w64-x86-64 and curl installed, run from the source root:

```sh
curl -fLO https://api.nuget.org/v3-flatcontainer/stub.system.data.sqlite.core.netframework/1.0.119/stub.system.data.sqlite.core.netframework.1.0.119.nupkg
python3 modern/build.py stub.system.data.sqlite.core.netframework.1.0.119.nupkg dist
```

Install dist/NppDB as above. The script verifies the NuGet package SHA-256, compiles all six managed projects and the native Windows loader, and packages the matching SQLite interop library. The original Visual Studio solution describes the legacy 32-bit build.

Based on gutkyu/NppDB b42c407, gutkyu/NppDB.MSSQL 57d6f1a and gutkyu/NppDB.SQLite 1e4e21d. Provider sources and licenses are under modern/providers. This is an unofficial compatibility build.

## Verification

Checked the x64 DLL's six native exports against the Notepad++ 8.9.9.1 loader. A 64-bit Mono harness with a simulated Notepad++ config-directory reply checked managed callback initialization, four menu commands and F9, both providers, a file-close notification with a buffer ID greater than 32 bits, and configuration save at shutdown. Interactive docking and live database queries still require a Windows test.

## Microsoft Access and PostgreSQL

For an existing installation of the x64 row-number-fix build, close Notepad++ and copy NppDB.AccessPostgres.dll into plugins/NppDB/managed. The binary ZIP also contains the complete plugin for a fresh install.

Use Database Connect Manager > Register and choose Microsoft Access or PostgreSQL. Right-click the connection and choose Open SQL document to run a selected query with F9. Right-click a table or view and choose Select first 100 rows for a preview.

* Access opens .mdb and .accdb files and can create a new .accdb. Use a 64-bit Microsoft ACE OLE DB provider (12.0 or 16.0). Microsoft 365 Access Runtime includes the engine. Leave the password empty for an unprotected database.
* PostgreSQL uses the 64-bit psqlODBC driver registered as PostgreSQL Unicode(x64). Enter the host, port, database, and username. The default port is 5432. Test connection uses the same driver and settings as the query window. The plugin lists readable tables and views by schema. Connection profiles omit passwords.
* Driver downloads: https://support.microsoft.com/en-us/access/download-and-install-microsoft-365-access-runtime and https://odbc.postgresql.org/

The connection dialogs, icons and empty Access template were adapted from the Azyaoffic/NppDB provider submodules NppDB.MSAccess (5592a4a) and NppDB.PostgreSQL (d7c97ec). The two providers share an adapter for this build's query and results interfaces. The fork's SQL analysis and AI prompt commands are outside this integration.

The provider discovery, profile serialization and PostgreSQL preview were tested with a simulated Notepad++ host and a live PostgreSQL 17.12 database. Reading Access data with the native Windows ACE provider needs a Windows test.

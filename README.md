# SqlConnnectedLite

A lightweight Windows desktop database client built with WPF.

## Project layout

```text
src/
  SqlConnnectedLite.App/                    WPF UI and view models
  SqlConnnectedLite.Core/                   Shared models and database-service contracts
  SqlConnnectedLite.Providers.Sqlite/       SQLite implementation
  SqlConnnectedLite.Providers.SqlServer/    SQL Server implementation
  SqlConnnectedLite.Providers.MySql/       MySQL implementation
```

The app depends on Core and the enabled provider projects. Each provider depends on Core; Core does not depend on concrete providers. Add another database by creating a `SqlConnnectedLite.Providers.<Database>` project and implementing `IDatabaseService`.

## Current scope

SQLite, SQL Server, and MySQL providers support connection testing, table listing, and SQL execution. The WPF client includes a connection form, object browser, SQL editor, and result grid. Connection credentials are held in memory only and are not persisted.

## Build

Open `SqlConnnectedLite.sln` in Visual Studio, or run:

```powershell
dotnet build .\SqlConnnectedLite.sln
```

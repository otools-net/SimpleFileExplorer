# Architecture: index of the notes

`agents/docs/architecture/`: how the app is put together. One line per note: open a note only when the work touches
what it covers. A new note gets its line here ([AGENTS.md](../../../AGENTS.md), "Keeping these notes current").

| Note | Covers | Code |
|---|---|---|
| [stack](stack.md) | technologies, external references | `Sfe.slnx` |
| [source-layout](source-layout.md) | **what each folder holds** (start here to find code) | `src/`, `tests/`, `build/` |
| [tenants](tenants.md) | libraries: one Core container each, DI rules | `Sfe.Api/Tenancy/` |
| [sessions-and-pipeline](sessions-and-pipeline.md) | cookie session, request guard, middleware order | `Sfe.Api/Security/`, `core/api/api.service.ts` |
| [client-routes](client-routes.md) | Angular routes, lazy loading, virtual directory | `src/Sfe.Web/src/app/` |
| [config-files](config-files.md) | appsettings files and source order | `Sfe.Api/appsettings*.json`, `Program.cs` |
| [app-version](app-version.md) | version at run time, in packages | `AppVersion`, `Directory.Build.props` |

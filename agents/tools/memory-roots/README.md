# What keeps objects alive (memory roots)

`Program.cs` reads a dump of a .NET process with ClrMD (`Microsoft.Diagnostics.Runtime`, the library behind
`dotnet-dump`; a NuGet package, nothing installed on the machine) and prints, for the objects of one type, the chains
of references from a GC root to them: what keeps them in memory. Made for the test suite's memory (plan 8.0,
2026-11-30), where it found every test server kept by timers. Not part of `Sfe.slnx`.

```sh
# 1. a dump of the test host at the moment that matters: TestServerMemoryTests writes one when it fails
SFE_TEST_DUMP='D:\TEMP\claude\sfe\server.dmp' node agents/tools/tests/run.mjs dotnet -- -p:SfeSkipWebClient=true \
  --filter "FullyQualifiedName~TestServerMemoryTests"

# 2. the chains to an app's root services (the default type), or to any other type, 10 paths at most
dotnet run --project agents/tools/memory-roots -- 'D:\TEMP\claude\sfe\server.dmp'
dotnet run --project agents/tools/memory-roots -- 'D:\TEMP\claude\sfe\server.dmp' Microsoft.Extensions.Hosting.Internal.Host 10
```

- A dump of the test host is ~300 MB: write it to `D:\TEMP` on this machine, delete it after.
- `MemoryProbe.DumpIfAsked()` (`tests/Sfe.Tests/Infrastructure/`) writes one from inside a test: .NET 10's
  `createdump` no longer takes a process id, it dumps the process that starts it.
- Stack roots are left out: in a dump they include slots no longer used (completed `async` methods showed there).
  Handles (`StrongHandle`: statics, timers) and the like are what keep objects for good.
- Paths are printed once each; the same chain through another object of the same types is not repeated.
- Read a chain from its root down. The suite's showed timers started while a test server started, whose
  `ExecutionContext` held `HostFactoryResolver+HostingListener` (the test factory), and ASP.NET's rate limiter: see
  [testing-backend](../../docs/development/testing-backend.md).

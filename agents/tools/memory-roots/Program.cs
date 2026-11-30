// What keeps objects of a type alive in a dump (README.md):
//   dotnet run --project agents/tools/memory-roots -- <dump> [type name] [paths shown]
// The default type is the root service provider of an app (a test server, in the suite's dumps).
using Microsoft.Diagnostics.Runtime;

var dumpPath = args.Length > 0 ? args[0] : throw new ArgumentException("usage: <dump> [type name] [paths shown]");
var typeName = args.Length > 1 ? args[1] : "Microsoft.Extensions.DependencyInjection.ServiceProvider";
var shown = args.Length > 2 ? int.Parse(args[2]) : 3;

using var target = DataTarget.LoadDump(dumpPath);
using var runtime = target.ClrVersions[0].CreateRuntime();
var heap = runtime.Heap;
var found = heap.EnumerateObjects().Where(o => o.Type?.Name == typeName).Select(o => o.Address).ToList();
Console.WriteLine($"{found.Count} objects of {typeName}");

var gcRoot = new GCRoot(heap, found);
var printed = 0;
var seen = new HashSet<string>();
foreach (var (root, path) in gcRoot.EnumerateRootPaths())
{
    // A dump's stack roots are imprecise (slots no longer used still point at objects): handles and statics only.
    if (root.RootKind == ClrRootKind.Stack)
        continue;
    var chain = new List<string>();
    for (var link = path; link is not null; link = link.Next)
        chain.Add(heap.GetObjectType(link.Object)?.Name ?? "?");
    var text = string.Join("\n    -> ", chain);
    if (!seen.Add(text))
        continue;
    Console.WriteLine($"\nroot {root.RootKind} ({root.Address:x}):\n    {text}");
    if (++printed >= shown)
        break;
}

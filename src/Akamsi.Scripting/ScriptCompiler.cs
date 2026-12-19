using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Akamsi.Scripting.Compilation;

public sealed record ScriptDiagnostic(string Id, string Message, int Line, int Column, bool IsError)
{
    public override string ToString() => $"({Line},{Column}) {(IsError ? "error" : "warning")} {Id}: {Message}";
}

public sealed class ScriptCompileResult
{
    public bool Success { get; init; }
    public IReadOnlyList<ScriptDiagnostic> Diagnostics { get; init; } = [];
    public IReadOnlyList<Type> BehaviourTypes { get; init; } = [];
    public ScriptLoadContext? Context { get; init; }
}

/// <summary>Collectible context so scripts can be hot-reloaded and unloaded without leaking memory.</summary>
public sealed class ScriptLoadContext() : AssemblyLoadContext("AkamsiScripts", isCollectible: true)
{
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // Share the abstractions assembly with the host so GameBehaviour types match.
        if (assemblyName.Name == typeof(GameBehaviour).Assembly.GetName().Name) return typeof(GameBehaviour).Assembly;
        return null;
    }
}

/// <summary>Compiles creator C# into an in-memory assembly after security analysis and budget instrumentation.</summary>
public static class ScriptCompiler
{
    private static ImmutableArray<MetadataReference>? s_refs;

    private static ImmutableArray<MetadataReference> References()
    {
        if (s_refs is { } r) return r;
        string tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? "";
        string[] wanted = ["System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Linq", "System.Text.RegularExpressions", "netstandard", "System.Memory"];
        var list = new List<MetadataReference>();
        foreach (string path in tpa.Split(Path.PathSeparator))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (wanted.Contains(name)) list.Add(MetadataReference.CreateFromFile(path));
        }
        list.Add(MetadataReference.CreateFromFile(typeof(GameBehaviour).Assembly.Location));
        s_refs = list.ToImmutableArray();
        return s_refs.Value;
    }

    /// <summary>Only checks (no emit): used by Studio's live diagnostics as the creator types.</summary>
    public static IReadOnlyList<ScriptDiagnostic> Check(IEnumerable<(string Name, string Source)> sources)
        => Compile(sources, emit: false).Diagnostics;

    public static ScriptCompileResult Compile(IEnumerable<(string Name, string Source)> sources, bool emit = true)
    {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp13);
        var trees = sources.Select(s => CSharpSyntaxTree.ParseText(s.Source, parse, path: s.Name)).ToList();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: false, optimizationLevel: OptimizationLevel.Release,
            nullableContextOptions: NullableContextOptions.Disable)
            .WithUsings("System", "System.Collections.Generic", "System.Linq", "Akamsi.Scripting");
        string asmName = "AkamsiScript_" + Guid.NewGuid().ToString("N");
        var compilation = CSharpCompilation.Create(asmName, trees, References(), options);

        var diags = new List<ScriptDiagnostic>();
        foreach (var d in compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning))
            diags.Add(ToDiag(d));
        foreach (var d in ScriptSecurity.Analyze(compilation)) diags.Add(ToDiag(d));
        bool ok = !diags.Any(d => d.IsError);
        if (!ok || !emit) return new ScriptCompileResult { Success = ok, Diagnostics = diags };

        // Instrument and re-compile for execution.
        var instrumented = trees.Select(t => CSharpSyntaxTree.Create((Microsoft.CodeAnalysis.CSharp.CSharpSyntaxNode)new BudgetRewriter().Visit(t.GetRoot()), parse, t.FilePath)).ToList();
        var exec = CSharpCompilation.Create(asmName, instrumented, References(), options);
        using var ms = new MemoryStream();
        var emitResult = exec.Emit(ms);
        if (!emitResult.Success)
        {
            diags.AddRange(emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(ToDiag));
            return new ScriptCompileResult { Success = false, Diagnostics = diags };
        }
        ms.Position = 0;
        var ctx = new ScriptLoadContext();
        var asm = ctx.LoadFromStream(ms);
        var types = asm.GetTypes().Where(t => !t.IsAbstract && typeof(GameBehaviour).IsAssignableFrom(t)).ToList();
        return new ScriptCompileResult { Success = true, Diagnostics = diags, BehaviourTypes = types, Context = ctx };
    }

    private static ScriptDiagnostic ToDiag(Diagnostic d)
    {
        var pos = d.Location.GetLineSpan().StartLinePosition;
        return new ScriptDiagnostic(d.Id, d.GetMessage(), pos.Line + 1, pos.Character + 1, d.Severity == DiagnosticSeverity.Error);
    }
}

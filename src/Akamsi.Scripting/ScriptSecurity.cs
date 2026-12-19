using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Akamsi.Scripting.Compilation;

/// <summary>
/// Semantic allowlist: every symbol a script touches must live in an allowed namespace/type.
/// This blocks file system, network, threads, reflection, interop, process and environment access at compile time.
/// It is a defense-in-depth layer for local play; untrusted online UGC additionally runs in an isolated worker process.
/// </summary>
public static class ScriptSecurity
{
    private static readonly HashSet<string> s_allowedNamespaces = new(StringComparer.Ordinal)
    {
        "Akamsi.Scripting", "System.Collections.Generic", "System.Linq", "System.Text",
    };

    // Specific System types that are safe (pure data / math).
    private static readonly HashSet<string> s_allowedSystemTypes = new(StringComparer.Ordinal)
    {
        "Object", "String", "Boolean", "Byte", "SByte", "Char", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64",
        "Single", "Double", "Decimal", "Math", "MathF", "Array", "Enum", "ValueType", "Void", "Nullable`1", "ValueTuple",
        "ValueTuple`1", "ValueTuple`2", "ValueTuple`3", "ValueTuple`4", "Func`1", "Func`2", "Func`3", "Func`4", "Action", "Action`1",
        "Action`2", "Action`3", "TimeSpan", "StringComparison", "StringComparer", "IComparable`1", "IEquatable`1", "Comparison`1",
        "Exception", "InvalidOperationException", "ArgumentException", "Attribute", "FormattableString", "IFormatProvider",
        "Index", "Range", "Span`1", "ReadOnlySpan`1", "MidpointRounding", "StringSplitOptions", "IDisposable", "Converter`2",
    };

    private static readonly HashSet<string> s_blockedTextTypes = new(StringComparer.Ordinal) { "Encoding" };

    public static List<Diagnostic> Analyze(CSharpCompilation compilation)
    {
        var problems = new List<Diagnostic>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();
            foreach (var node in root.DescendantNodes())
            {
                switch (node)
                {
                    case UnsafeStatementSyntax or FixedStatementSyntax or StackAllocArrayCreationExpressionSyntax or PointerTypeSyntax or FunctionPointerTypeSyntax:
                        problems.Add(Error(node, "AKS001", "Unsafe code is not allowed in Akamsi scripts."));
                        continue;
                    case UsingDirectiveSyntax u when u.Name is not null && !IsAllowedNamespace(u.Name.ToString()) && u.Name.ToString() != "System":
                        problems.Add(Error(node, "AKS002", $"Namespace '{u.Name}' is not available to scripts."));
                        continue;
                    case AttributeSyntax a when a.Name.ToString().Contains("DllImport") || a.Name.ToString().Contains("LibraryImport"):
                        problems.Add(Error(node, "AKS003", "Native interop is not allowed."));
                        continue;
                    case IdentifierNameSyntax { Identifier.Text: "dynamic" }:
                        problems.Add(Error(node, "AKS004", "'dynamic' is not allowed."));
                        continue;
                }
                if (node is not (IdentifierNameSyntax or GenericNameSyntax or QualifiedNameSyntax or MemberAccessExpressionSyntax or ObjectCreationExpressionSyntax or InvocationExpressionSyntax))
                    continue;
                var symbol = model.GetSymbolInfo(node).Symbol;
                if (symbol is null) continue;
                string? reason = Check(symbol, compilation.Assembly);
                if (reason is not null) problems.Add(Error(node, "AKS010", reason));
            }
        }
        // De-duplicate same message at same location
        return problems.GroupBy(d => (d.Location.SourceSpan, d.GetMessage())).Select(g => g.First()).ToList();
    }

    private static bool IsAllowedNamespace(string ns) =>
        s_allowedNamespaces.Contains(ns) || ns.StartsWith("Akamsi.Scripting", StringComparison.Ordinal);

    private static string? Check(ISymbol symbol, IAssemblySymbol scriptAssembly)
    {
        if (symbol is ILocalSymbol or IParameterSymbol or ILabelSymbol or IRangeVariableSymbol or IDiscardSymbol or ITypeParameterSymbol)
            return null;
        if (symbol is INamespaceSymbol nsSym)
        {
            string full = nsSym.ToDisplayString();
            if (full is "System" or "Akamsi" || full.StartsWith("System.Collections", StringComparison.Ordinal) || IsAllowedNamespace(full)) return null;
            return $"Namespace '{full}' is not available to scripts.";
        }
        // Anything declared in the script itself is fine.
        if (SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, scriptAssembly)) return null;

        INamedTypeSymbol? type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
        if (symbol is IArrayTypeSymbol arr) type = arr.ElementType as INamedTypeSymbol;
        if (type is null) return null;
        while (type.ContainingType is not null) type = type.ContainingType;
        string ns = type.ContainingNamespace?.ToDisplayString() ?? "";
        string meta = type.MetadataName;

        if (IsAllowedNamespace(ns))
        {
            if (ns == "System.Text" && s_blockedTextTypes.Contains(meta)) return $"'{type.Name}' is not available to scripts.";
            return null;
        }
        if (ns == "System" && s_allowedSystemTypes.Contains(meta))
        {
            if (symbol.Name is "GetType" or "MemberwiseClone")
                return $"'{symbol.Name}' (reflection) is not available to scripts.";
            return null;
        }
        return $"'{type.ToDisplayString()}' is not available to scripts (allowed: Akamsi.Scripting API, math, strings, collections, LINQ).";
    }

    private static Diagnostic Error(SyntaxNode node, string id, string message) =>
        Diagnostic.Create(new DiagnosticDescriptor(id, "Script security", message, "Security", DiagnosticSeverity.Error, true), node.GetLocation());
}

/// <summary>
/// Rewrites scripts so each loop iteration calls <c>__Budget.Tick()</c> and each method body is wrapped in
/// <c>__Budget.Enter()/Exit()</c>. The host resets the budget before each callback.
/// </summary>
internal sealed class BudgetRewriter : CSharpSyntaxRewriter
{
    private static readonly StatementSyntax TickStatement = SyntaxFactory.ParseStatement("global::Akamsi.Scripting.__Budget.Tick();");
    private static readonly StatementSyntax EnterStatement = SyntaxFactory.ParseStatement("global::Akamsi.Scripting.__Budget.Enter();");
    private static readonly StatementSyntax ExitStatement = SyntaxFactory.ParseStatement("global::Akamsi.Scripting.__Budget.Exit();");

    private static BlockSyntax WithTick(StatementSyntax body) =>
        body is BlockSyntax b ? b.WithStatements(b.Statements.Insert(0, TickStatement)) : SyntaxFactory.Block(TickStatement, body);

    public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax node)
    {
        var n = (WhileStatementSyntax)base.VisitWhileStatement(node)!;
        return n.WithStatement(WithTick(n.Statement));
    }

    public override SyntaxNode? VisitDoStatement(DoStatementSyntax node)
    {
        var n = (DoStatementSyntax)base.VisitDoStatement(node)!;
        return n.WithStatement(WithTick(n.Statement));
    }

    public override SyntaxNode? VisitForStatement(ForStatementSyntax node)
    {
        var n = (ForStatementSyntax)base.VisitForStatement(node)!;
        return n.WithStatement(WithTick(n.Statement));
    }

    public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node)
    {
        var n = (ForEachStatementSyntax)base.VisitForEachStatement(node)!;
        return n.WithStatement(WithTick(n.Statement));
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        var n = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
        if (n.Modifiers.Any(SyntaxKind.AbstractKeyword) || n.Modifiers.Any(SyntaxKind.ExternKeyword)) return n;
        BlockSyntax? body = n.Body;
        if (body is null && n.ExpressionBody is { } expr)
        {
            bool isVoid = n.ReturnType is PredefinedTypeSyntax p && p.Keyword.IsKind(SyntaxKind.VoidKeyword);
            body = SyntaxFactory.Block(isVoid ? SyntaxFactory.ExpressionStatement(expr.Expression) : SyntaxFactory.ReturnStatement(expr.Expression));
            n = n.WithExpressionBody(null).WithSemicolonToken(default);
        }
        if (body is null) return n;
        var wrapped = SyntaxFactory.Block(
            EnterStatement,
            SyntaxFactory.TryStatement(body, default, SyntaxFactory.FinallyClause(SyntaxFactory.Block(ExitStatement))));
        return n.WithBody(wrapped);
    }
}

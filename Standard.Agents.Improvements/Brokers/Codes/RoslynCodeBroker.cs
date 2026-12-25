// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Standard.Agents.Improvements.Models.Codes;

namespace Standard.Agents.Improvements.Brokers.Codes;

// Compiles the agent's own C# with a fixed runner into a console program for the sandbox. Before
// anything can run, every name the code uses is resolved and held to a list of what it may touch:
// text, numbers, time, collections. Files, the network, processes, the environment, threads and
// reflection are not on it, and a name nobody decided to allow is refused. The tools are read from
// the source, so describing them runs none of the agent's code either.
public sealed class RoslynCodeBroker : ICodeBroker
{
    private const string RunnerPath = "<runner>";
    private const string RunnerResource = "Standard.Agents.Improvements.Prompts.sandbox-runner.txt";

    private static readonly string[] allowedNamespaces =
    [
        "System.Collections.Generic",
        "System.Globalization",
        "System.Linq",
        "System.Text",
        "System.Text.Json",
        "System.Text.Json.Nodes",
        "System.Text.RegularExpressions"
    ];

    private static readonly HashSet<string> allowedSystemTypes =
    [
        "Action", "Array", "ArgumentException", "ArgumentNullException", "ArgumentOutOfRangeException",
        "Boolean", "Byte", "Char", "Comparison", "Convert", "DateOnly", "DateTime", "DateTimeKind",
        "DateTimeOffset", "DayOfWeek", "Decimal", "DivideByZeroException", "Double", "Enum",
        "Exception", "FormatException", "Func", "Guid", "IComparable", "IDisposable", "IEquatable",
        "IFormatProvider", "IFormattable", "Index", "Int16", "Int32", "Int64", "InvalidOperationException",
        "IndexOutOfRangeException", "Lazy", "Math", "MathF", "MidpointRounding", "NotSupportedException",
        "Nullable", "Object", "OverflowException", "Predicate", "Random", "Range", "ReadOnlySpan",
        "SByte", "Single", "Span", "String", "StringComparer", "StringComparison", "StringSplitOptions",
        "TimeOnly", "TimeSpan", "TimeZoneInfo", "Tuple", "UInt16", "UInt32", "UInt64", "Uri",
        "UriFormatException", "UriKind", "ValueTuple", "ValueType", "Void"
    ];

    private static readonly string[] referencedAssemblies =
    [
        "System.Private.CoreLib", "System.Private.Uri", "System.Runtime", "System.Runtime.Extensions",
        "System.Collections", "System.Console", "System.Linq", "System.Memory", "System.Text.Json",
        "System.Text.RegularExpressions", "System.Text.Encoding.Extensions", "System.Globalization"
    ];

    private static readonly Lazy<IReadOnlyList<MetadataReference>> references = new(LoadReferences);

    public ValueTask<CompiledCode> CompileAsync(
        IReadOnlyDictionary<string, string> sources,
        CancellationToken cancellationToken)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);

        SyntaxTree usings = CSharpSyntaxTree.ParseText(
            "global using System; global using System.Collections.Generic; global using System.Globalization; "
                + "global using System.Linq; global using System.Text; global using System.Text.RegularExpressions;",
            parseOptions,
            RunnerPath,
            cancellationToken: cancellationToken);

        SyntaxTree[] own =
            [.. sources.Select(source => CSharpSyntaxTree.ParseText(
                source.Value, parseOptions, source.Key, cancellationToken: cancellationToken))];

        CSharpCompilation compilation = CSharpCompilation.Create(
            "AgentCode",
            [usings, CSharpSyntaxTree.ParseText(ReadRunner(), parseOptions, RunnerPath, cancellationToken: cancellationToken), .. own],
            references.Value,
            new CSharpCompilationOptions(
                OutputKind.ConsoleApplication,
                mainTypeName: "SandboxRunner",
                allowUnsafe: false,
                nullableContextOptions: NullableContextOptions.Disable,
                deterministic: true));

        CodeTool[] tools = [.. own.SelectMany(tree => Tools(compilation, tree))];

        SyntaxTree table = CSharpSyntaxTree.ParseText(Table(tools), parseOptions, RunnerPath, cancellationToken: cancellationToken);
        compilation = compilation.AddSyntaxTrees(table);

        using var image = new MemoryStream();
        var emitted = compilation.Emit(image, cancellationToken: cancellationToken);

        List<string> problems =
        [
            .. emitted.Diagnostics
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .Select(Describe)
                .Take(8)
        ];

        if (problems.Count == 0)
        {
            problems.AddRange(own.SelectMany(tree => Forbidden(compilation, tree)).Distinct().Take(8));
        }

        return ValueTask.FromResult(
            new CompiledCode(tools, problems.Count == 0 ? image.ToArray() : [], problems));
    }

    // A tool is a public static class with "public static string Run(string)". Its Description is
    // a constant, so it is read rather than run.
    private static IEnumerable<CodeTool> Tools(CSharpCompilation compilation, SyntaxTree tree)
    {
        SemanticModel model = compilation.GetSemanticModel(tree);

        foreach (ClassDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol
                { IsStatic: true, DeclaredAccessibility: Accessibility.Public, ContainingType: null } type
                || type.ContainingNamespace.IsGlobalNamespace is false)
            {
                continue;
            }

            bool runs = type.GetMembers("Run").OfType<IMethodSymbol>().Any(method =>
                method is { IsStatic: true, DeclaredAccessibility: Accessibility.Public, Parameters.Length: 1, IsGenericMethod: false }
                    && method.ReturnType.SpecialType == SpecialType.System_String
                    && method.Parameters[0].Type.SpecialType == SpecialType.System_String);

            if (runs)
            {
                string description = type.GetMembers("Description").OfType<IFieldSymbol>()
                    .FirstOrDefault(field => field.HasConstantValue)?.ConstantValue as string ?? string.Empty;

                yield return new CodeTool(type.Name, description);
            }
        }
    }

    private static string Table(IEnumerable<CodeTool> tools)
    {
        var text = new StringBuilder("internal static class SandboxTools { internal static string Run(string tool, string input) => tool switch { ");

        foreach (string name in tools.Select(tool => tool.Name).Distinct(StringComparer.Ordinal))
        {
            text.Append($"\"{name}\" => global::{name}.Run(input), ");
        }

        return text.Append("_ => throw new global::System.InvalidOperationException(\"There is no tool named \" + tool) }; }").ToString();
    }

    private static IEnumerable<string> Forbidden(CSharpCompilation compilation, SyntaxTree tree)
    {
        SemanticModel model = compilation.GetSemanticModel(tree);

        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            if (node is TypeOfExpressionSyntax or UnsafeStatementSyntax or FunctionPointerTypeSyntax)
            {
                yield return $"{Place(node)}: '{node}' is not allowed in the sandbox";

                continue;
            }

            // A namespace name is not a use; what is used from it is judged on its own.
            if (node is not (ExpressionSyntax or AttributeSyntax or ConstructorInitializerSyntax)
                || node.FirstAncestorOrSelf<UsingDirectiveSyntax>() is not null)
            {
                continue;
            }

            SymbolInfo info = model.GetSymbolInfo(node);

            foreach (ISymbol symbol in info.Symbol is null ? info.CandidateSymbols : [info.Symbol])
            {
                if (Refused(symbol) is string name)
                {
                    yield return $"{Place(node)}: '{name}' is not allowed in the sandbox";
                }
            }

            if (node is ExpressionSyntax expression
                && model.GetTypeInfo(expression).Type is ITypeSymbol type
                && Refused(type) is string typeName)
            {
                yield return $"{Place(node)}: '{typeName}' is not allowed in the sandbox";
            }
        }
    }

    private static string? Refused(ISymbol symbol)
    {
        switch (symbol)
        {
            case INamespaceSymbol or ILocalSymbol or IParameterSymbol or IRangeVariableSymbol or ILabelSymbol
                or IDiscardSymbol or IPreprocessingSymbol or ITypeParameterSymbol:
                return null;

            case IDynamicTypeSymbol or IPointerTypeSymbol or IFunctionPointerTypeSymbol:
                return symbol.ToDisplayString();

            case IArrayTypeSymbol array:
                return Refused(array.ElementType);

            case IMethodSymbol { Name: "GetType", ContainingType.SpecialType: SpecialType.System_Object }:
                return "GetType";

            // What this code declares itself is its own, unless it is bound outside managed code.
            case IMethodSymbol { IsExtern: true } external when external.Locations.Any(location => location.IsInSource):
                return $"extern {external.Name}";

            case INamedTypeSymbol type:
                return Allowed(type) ? type.TypeArguments.Select(Refused).FirstOrDefault(name => name is not null)
                    : type.ToDisplayString();

            case { ContainingType: INamedTypeSymbol containing } when Allowed(containing) is false:
                return $"{containing.ToDisplayString()}.{symbol.Name}";

            default:
                return null;
        }
    }

    private static bool Allowed(INamedTypeSymbol type)
    {
        INamedTypeSymbol outermost = type;

        while (outermost.ContainingType is not null)
        {
            outermost = outermost.ContainingType;
        }

        if (outermost.Locations.Any(location => location.IsInSource)
            || outermost.IsAnonymousType || outermost.IsTupleType || outermost.TypeKind == TypeKind.Error)
        {
            return true;
        }

        string space = outermost.ContainingNamespace.ToDisplayString();

        return allowedNamespaces.Contains(space)
            || (space == "System" && allowedSystemTypes.Contains(outermost.Name));
    }

    private static string Describe(Diagnostic diagnostic)
    {
        FileLinePositionSpan span = diagnostic.Location.GetLineSpan();

        return $"{span.Path}({span.StartLinePosition.Line + 1}): {diagnostic.Id} {diagnostic.GetMessage()}";
    }

    private static string Place(SyntaxNode node)
    {
        FileLinePositionSpan span = node.GetLocation().GetLineSpan();

        return $"{span.Path}({span.StartLinePosition.Line + 1})";
    }

    private static string ReadRunner()
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(RunnerResource)!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    private static IReadOnlyList<MetadataReference> LoadReferences()
    {
        string trusted = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;

        MetadataReference[] found =
        [
            .. trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => referencedAssemblies.Contains(Path.GetFileNameWithoutExtension(path)))
                .Select(path => MetadataReference.CreateFromFile(path))
        ];

        return found.Length > 0
            ? found
            : throw new IOException(
                "The agent's own code cannot be compiled here: this program was published as a single "
                    + "file, so the .NET assemblies it would compile against are not on disk.");
    }
}

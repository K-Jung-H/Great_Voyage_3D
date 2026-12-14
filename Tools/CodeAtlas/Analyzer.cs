using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Xml.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

var selected = File.ReadAllLines(args[1]).ToHashSet(StringComparer.Ordinal);
var projects = Directory.GetFiles(".", "*.csproj").Where(p => p.Contains("Assembly-CSharp")).Select(p => XDocument.Load(p)).ToArray();
IEnumerable<string> Values(string k) => projects.SelectMany(p => p.Descendants().Where(e => e.Name.LocalName == k).Select(e => e.Value)).Distinct();
var refs = Values("HintPath").Where(File.Exists).Concat(Directory.GetFiles("Library/ScriptAssemblies", "*.dll").Where(p => !Regex.IsMatch(Path.GetFileName(p), "^(GreatVoyage|Assembly-CSharp)"))).DistinctBy(Path.GetFileName).Select(p => MetadataReference.CreateFromFile(p)).ToList();
var options = new CSharpParseOptions(preprocessorSymbols: Values("DefineConstants").SelectMany(x => x.Split(';')).Where(x => x.Length > 0).Distinct());
var trees = Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories).Order().Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), options, p.Replace('\\', '/'))).ToArray();
var c = CSharpCompilation.Create("Index", trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
var errors = c.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
Console.WriteLine($"errors {errors.Length}");
foreach (var e in errors.Take(8))
    Console.WriteLine(e);
if (errors.Length != 0)
    return 1;
var files = new List<object>();
int Line(SyntaxNode n) => n.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
string Id(ISymbol s) => s.OriginalDefinition.GetDocumentationCommentId() ?? s.ToDisplayString();
foreach (var tree in trees.Where(tree => selected.Contains(tree.FilePath)))
{
    var model = c.GetSemanticModel(tree);
    var root = tree.GetRoot();
    var symbols = new List<object>();
    var edges = new HashSet<(string from, string to, string kind, int line)>();
    foreach (var n in root.DescendantNodes())
    {
        if (n is BaseTypeDeclarationSyntax or BaseMethodDeclarationSyntax or PropertyDeclarationSyntax or EventDeclarationSyntax or DelegateDeclarationSyntax or EnumMemberDeclarationSyntax or LocalFunctionStatementSyntax or IndexerDeclarationSyntax || n is VariableDeclaratorSyntax && n.Parent?.Parent is BaseFieldDeclarationSyntax)
        {
            var s = model.GetDeclaredSymbol(n);
            if (s == null)
                continue;
            var attrs = s.GetAttributes().Select(a => a.AttributeClass?.Name).ToArray();
            var end = n.GetLocation().GetLineSpan().EndLinePosition.Line + 1;
            symbols.Add(new { id = Id(s), name = s.Name, kind = s is INamedTypeSymbol t ? t.TypeKind.ToString() : s.Kind.ToString(), owner = s.ContainingType == null ? null : Id(s.ContainingType), signature = s.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat), output = (s as IMethodSymbol)?.ReturnType.ToDisplayString() ?? (s as IFieldSymbol)?.Type.ToDisplayString() ?? (s as IPropertySymbol)?.Type.ToDisplayString(), access = s.DeclaredAccessibility.ToString(), attrs, line = Line(n), end, role = "" });
        }

        if (n is not (SimpleNameSyntax or InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax))
            continue;
        var target = model.GetSymbolInfo(n).Symbol;
        if (target is not (IMethodSymbol or INamedTypeSymbol or IFieldSymbol or IEventSymbol or IPropertySymbol))
            continue;
        var source = model.GetEnclosingSymbol(n.SpanStart);
        while (source is IMethodSymbol m && (m.MethodKind == MethodKind.AnonymousFunction || m.AssociatedSymbol != null))
            source = m.AssociatedSymbol ?? m.ContainingSymbol;
        if (source is IFieldSymbol { AssociatedSymbol: { } member })
            source = member;
        if (source == null)
            continue;
        string kind = n switch
        {
            InvocationExpressionSyntax => "call",
            BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax => "new",
            _ when target is IMethodSymbol => "methodRef",
            _ when target is INamedTypeSymbol => "type",
            _ => "member"
        };
        if (!target.Locations.Any(l => l.IsInSource))
        {
            if (kind != "call" && kind != "new")
                continue;
            kind = "external";
        }

        if (kind == "methodRef" && n.Ancestors().OfType<InvocationExpressionSyntax>().Any(i => i.Expression.Span.Contains(n.Span) && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(i).Symbol, target)))
            continue;
        edges.Add((Id(source), Id(target), kind, Line(n)));
    }

    var multi = root.DescendantNodes().OfType<StatementSyntax>().Where(n => n is ExpressionStatementSyntax or ReturnStatementSyntax or LocalDeclarationStatementSyntax or ThrowStatementSyntax).GroupBy(Line).Where(g => g.Count() > 1).Select(g => g.Key);
    var inline = root.DescendantNodes().OfType<IfStatementSyntax>().Where(i => i.Statement is not BlockSyntax && Line(i) == Line(i.Statement)).Select(i => Line(i));
    files.Add(new { path = tree.FilePath, lines = tree.GetText().Lines.Count, symbols, edges = edges.Select(e => new { e.from, e.to, e.kind, e.line }), multi, inline });
}

File.WriteAllText(args[0], JsonSerializer.Serialize(files));
return 0;

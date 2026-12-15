using DemographCube.Application.Interfaces;
using DemographCube.Domain.Enums;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DemographCube.Infrastructure.Persistence;

public sealed class QueryAuditingService : IQueryAuditingService
{
    private static readonly CSharpParseOptions ScriptParseOptions =
        new(kind: SourceCodeKind.Script);

    private static readonly HashSet<string> AllowedEntities =
        new(Enum.GetNames<EntityTypes>(), StringComparer.Ordinal);

    private static readonly HashSet<string> AllowedRootIdentifiers =
        new(StringComparer.Ordinal) { "_context", "Math" };

    private static readonly HashSet<string> AllowedAsyncTerminals =
        new(StringComparer.Ordinal)
        {
            "ToListAsync",
            "ToArrayAsync",
            "FirstOrDefaultAsync",
            "FirstAsync",
            "SingleOrDefaultAsync",
            "SingleAsync",
            "CountAsync",
            "LongCountAsync",
            "SumAsync",
            "AverageAsync",
            "MinAsync",
            "MaxAsync",
            "AnyAsync"
        };

    private static readonly HashSet<string> AllowedMethods =
        new(AllowedAsyncTerminals, StringComparer.Ordinal)
        {
            "Where", "Select", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending",
            "GroupBy", "Take", "Skip", "Distinct", "AsNoTracking",
            "Count", "LongCount", "Sum", "Average", "Min", "Max", "Any",
            "Contains", "StartsWith", "EndsWith", "ToLower", "ToUpper", "Trim",
            "Equals", "Round", "Abs", "Floor", "Ceiling"
        };

    public (bool success, string message) CheckTheQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return (false, "Query is not safe");
        }

        var tree = CSharpSyntaxTree.ParseText(query.Trim(), ScriptParseOptions);
        if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return (false, "Query is not safe");
        }

        var root = tree.GetCompilationUnitRoot();
        if (root.ContainsDirectives || root.Usings.Count > 0 || root.Members.Count != 1)
        {
            return (false, "Query is not safe");
        }

        if (root.Members[0] is not GlobalStatementSyntax { Statement: ExpressionStatementSyntax { Expression: AwaitExpressionSyntax awaitExpr } })
        {
            return (false, "Query is not safe");
        }

        if (!StartsWithAllowedEntity(awaitExpr.Expression) || !EndsWithAllowedAsyncTerminal(awaitExpr.Expression))
        {
            return (false, "Query is not safe");
        }

        var allAllowed = awaitExpr.Expression
            .DescendantNodesAndSelf()
            .All(IsNodeAllowed);

        return allAllowed
            ? (true, "Query is safe")
            : (false, "Query is not safe");
    }

    private static bool StartsWithAllowedEntity(ExpressionSyntax expr)
    {
        var current = expr;
        while (current is InvocationExpressionSyntax invocation)
        {
            if (invocation.Expression is MemberAccessExpressionSyntax ma)
            {
                current = ma.Expression;
            }
            else
            {
                return false;
            }
        }

        return current is MemberAccessExpressionSyntax
        {
            Expression: IdentifierNameSyntax { Identifier.ValueText: "_context" },
            Name: IdentifierNameSyntax name
        } && AllowedEntities.Contains(name.Identifier.ValueText);
    }

    private static bool EndsWithAllowedAsyncTerminal(ExpressionSyntax expr)
        => expr is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax { Name: SimpleNameSyntax name }
        } && AllowedAsyncTerminals.Contains(name.Identifier.ValueText);

    private static bool IsNodeAllowed(SyntaxNode node)
    {
        return node switch
        {
            InvocationExpressionSyntax invocation => IsAllowedInvocation(invocation),
            MemberAccessExpressionSyntax memberAccess => IsAllowedMemberAccess(memberAccess),
            IdentifierNameSyntax identifier => IsAllowedIdentifier(identifier),
            CastExpressionSyntax cast => IsAllowedPrimitiveType(cast.Type),
            SimpleLambdaExpressionSyntax simpleLambda => !simpleLambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            ParenthesizedLambdaExpressionSyntax parenLambda => !parenLambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            ParameterSyntax parameter => parameter.Type is null,

            ArgumentListSyntax
                or ArgumentSyntax
                or ParameterListSyntax
                or LiteralExpressionSyntax
                or BinaryExpressionSyntax
                or PrefixUnaryExpressionSyntax
                or ParenthesizedExpressionSyntax
                or ConditionalExpressionSyntax
                or IsPatternExpressionSyntax
                or ConstantPatternSyntax
                or UnaryPatternSyntax
                or BinaryPatternSyntax
                or AnonymousObjectCreationExpressionSyntax
                or AnonymousObjectMemberDeclaratorSyntax
                or NameEqualsSyntax
                or CollectionExpressionSyntax
                or ExpressionElementSyntax
                or ImplicitArrayCreationExpressionSyntax
                or InitializerExpressionSyntax
                or PredefinedTypeSyntax
                or NullableTypeSyntax => true,

            _ => false
        };
    }

    private static bool IsAllowedInvocation(InvocationExpressionSyntax invocation)
        => invocation.Expression is MemberAccessExpressionSyntax { Name: SimpleNameSyntax name }
           && AllowedMethods.Contains(name.Identifier.ValueText);

    private static bool IsAllowedMemberAccess(MemberAccessExpressionSyntax memberAccess)
    {
        var target = memberAccess.Expression;
        while (target is ParenthesizedExpressionSyntax parenthesized)
        {
            target = parenthesized.Expression;
        }

        if (target is IdentifierNameSyntax { Identifier.ValueText: "_context" })
        {
            return memberAccess.Name is IdentifierNameSyntax entityName
                && AllowedEntities.Contains(entityName.Identifier.ValueText);
        }

        return memberAccess.Kind() == SyntaxKind.SimpleMemberAccessExpression;
    }

    private static bool IsAllowedIdentifier(IdentifierNameSyntax identifier)
    {
        // Member name on the right side of '.' (e.g., x.CityName or .ToListAsync) or anonymous property name
        if (identifier.Parent is MemberAccessExpressionSyntax ma && ma.Name == identifier)
        {
            return true;
        }

        if (identifier.Parent is NameEqualsSyntax)
        {
            return true;
        }

        var name = identifier.Identifier.ValueText;
        return AllowedRootIdentifiers.Contains(name) || IsDeclaredInEnclosingLambda(identifier, name);
    }

    private static bool IsDeclaredInEnclosingLambda(SyntaxNode node, string name)
    {
        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is SimpleLambdaExpressionSyntax simple &&
                simple.Parameter.Identifier.ValueText == name)
            {
                return true;
            }

            if (parent is ParenthesizedLambdaExpressionSyntax parenthesized &&
                parenthesized.ParameterList.Parameters.Any(p => p.Identifier.ValueText == name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAllowedPrimitiveType(TypeSyntax type)
        => type is PredefinedTypeSyntax
           || type is NullableTypeSyntax { ElementType: PredefinedTypeSyntax };
}

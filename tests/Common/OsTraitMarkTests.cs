using System.Reflection;

#pragma warning disable IL2026, IL2070, IL2075 // Reflection is fine in tests: they are never trimmed.

namespace Geeratya.Tests.Common;

/// <summary>
/// Every test class says where it runs (#1155): <c>Os=Independent</c> (logic, Linux only) or <c>Os=Platform</c> (Linux
/// and Windows). Linked into every test project by <c>tests/Directory.Build.props</c>, so a project with an unmarked
/// class fails.
/// </summary>
[Trait("Os", "Platform")]
public sealed class OsTraitMarkTests
{
    [Fact]
    public void GivenTheTestClassesOfThisProject_WhenReadingTheirOsMarks_ThenEachClassHasExactlyOne()
    {
        var offenders = typeof(OsTraitMarkTests).Assembly.GetTypes()
            .Where(type => (!type.IsAbstract || type.IsSealed) && TestMethods(type).Any()) // Sealed and abstract: static.
            .Select(type => (Type: type, Marks: OsMarks(type)))
            .Where(entry => entry.Marks is not (["Independent"] or ["Platform"]))
            .Select(entry => $"{entry.Type.FullName} [{string.Join(", ", entry.Marks)}]")
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"Mark with [Trait(\"Os\", \"Independent\")] or [Trait(\"Os\", \"Platform\")] (testing skill): {string.Join("; ", offenders)}");
    }

    [Fact]
    public void GivenTheTestMethodsOfThisProject_WhenReadingTheirTraits_ThenNoneCarriesAnOsMarkOfItsOwn()
    {
        var offenders = typeof(OsTraitMarkTests).Assembly.GetTypes()
            .SelectMany(TestMethods)
            .Where(method => OsMarks(method).Length > 0)
            .Select(method => $"{method.DeclaringType?.FullName}.{method.Name}")
            .ToList();

        Assert.True(offenders.Count == 0, $"The Os mark belongs on the class: {string.Join("; ", offenders)}");
    }

    private static IEnumerable<MethodInfo> TestMethods(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .Where(method => method.GetCustomAttributes<FactAttribute>(inherit: true).Any());

    // Xunit 2 keeps the trait's name and value only in the attribute's constructor arguments.
    private static string[] OsMarks(MemberInfo member)
    {
        var declarations = new List<MemberInfo> { member };

        for (var parent = (member as Type)?.BaseType; parent is not null; parent = parent.BaseType)
        {
            declarations.Add(parent);
        }

        return
        [
            .. declarations
                .SelectMany(declaration => declaration.GetCustomAttributesData())
                .Where(data => data.AttributeType == typeof(TraitAttribute))
                .Where(data => data.ConstructorArguments[0].Value is "Os")
                .Select(data => (string)data.ConstructorArguments[1].Value!),
        ];
    }
}

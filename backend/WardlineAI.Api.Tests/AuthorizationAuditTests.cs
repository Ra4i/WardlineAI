using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WardlineAI.Api.Tests;

public class AuthorizationAuditTests
{
    [Fact]
    public void Every_controller_action_is_explicitly_authorized_or_explicitly_anonymous()
    {
        var controllerTypes = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .ToList();

        Assert.NotEmpty(controllerTypes);

        var violations = new List<string>();

        foreach (var controllerType in controllerTypes)
        {
            var classIsProtected = HasAttribute<AuthorizeAttribute>(controllerType);
            var classIsAnonymous = HasAttribute<AllowAnonymousAttribute>(controllerType);

            foreach (var action in ActionMethods(controllerType))
            {
                var actionIsProtected = HasAttribute<AuthorizeAttribute>(action);
                var actionIsAnonymous = HasAttribute<AllowAnonymousAttribute>(action);

                var isExplicit = classIsProtected || classIsAnonymous || actionIsProtected || actionIsAnonymous;

                if (!isExplicit)
                {
                    violations.Add($"{controllerType.Name}.{action.Name}");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "These actions carry neither [Authorize] nor [AllowAnonymous], on themselves or their "
            + $"controller, and are reachable with no explicit access decision: {string.Join(", ", violations)}");
    }

    private static IEnumerable<MethodInfo> ActionMethods(Type controllerType) =>
        controllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName);

    private static bool HasAttribute<TAttribute>(MemberInfo member) where TAttribute : Attribute =>
        member.GetCustomAttributes(typeof(TAttribute), inherit: true).Length > 0;
}

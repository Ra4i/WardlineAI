using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WardlineAI.Api.Tests;

// TASK-032's audit line: every action on every real controller is either
// explicitly authorized or explicitly anonymous — never merely unmarked,
// which today happens to behave as open (SetDefaultPolicy only decides what
// a bare [Authorize] means; it does not protect an action carrying neither
// attribute at all). This is a regression guard, not a fix: at the time it
// was written every controller already passed it — see the summary this
// task's report gives for what the audit actually found.
//
// Scoped to typeof(Program).Assembly deliberately: test-only controllers
// like ErrorTestController and ProtectedTestController live in this test
// assembly instead, precisely so they can exercise error/auth shapes
// without needing the same policy the shipped API requires everywhere.
public class AuthorizationAuditTests
{
    [Fact]
    public void Every_controller_action_is_explicitly_authorized_or_explicitly_anonymous()
    {
        var controllerTypes = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .ToList();

        // A guard against the guard: if this ever comes back empty, the
        // audit below would trivially "pass" having checked nothing.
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

    // Public instance methods declared directly on the controller — not
    // inherited from ControllerBase, and not a property accessor a
    // framework convention adds (get_ModelState and friends).
    private static IEnumerable<MethodInfo> ActionMethods(Type controllerType) =>
        controllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName);

    private static bool HasAttribute<TAttribute>(MemberInfo member) where TAttribute : Attribute =>
        member.GetCustomAttributes(typeof(TAttribute), inherit: true).Length > 0;
}

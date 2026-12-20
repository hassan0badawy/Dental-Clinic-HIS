using System.Reflection;
using DentalClinic.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace DentalClinic.Tests;

public sealed class AdminAndContactControllerTests
{
    [Fact]
    public void AdminController_RequiresAdminRoleAndUsesExpectedRoute()
    {
        var authorizeAttr = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>(inherit: true);
        Assert.NotNull(authorizeAttr);
        Assert.Equal("Admin", authorizeAttr!.Roles);

        var routeAttr = typeof(AdminController).GetCustomAttribute<RouteAttribute>(inherit: true);
        Assert.NotNull(routeAttr);
        Assert.Equal("api/admin", routeAttr!.Template);
    }

    [Fact]
    public void ContactController_UsesExpectedRouteAndAllowsAnonymousPost()
    {
        var routeAttr = typeof(ContactController).GetCustomAttribute<RouteAttribute>(inherit: true);
        Assert.NotNull(routeAttr);
        Assert.Equal("api/contact", routeAttr!.Template);

        var submitMethod = typeof(ContactController).GetMethod(nameof(ContactController.Submit));
        Assert.NotNull(submitMethod);

        Assert.NotNull(submitMethod!.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
        Assert.NotNull(submitMethod.GetCustomAttribute<HttpPostAttribute>(inherit: true));
    }

    [Theory]
    [InlineData(nameof(AdminController.GetStats), typeof(HttpGetAttribute), "stats")]
    [InlineData(nameof(AdminController.GetAppointmentsByStatus), typeof(HttpGetAttribute), "stats/appointments")]
    [InlineData(nameof(AdminController.GetCompletedVisitsPerMonth), typeof(HttpGetAttribute), "stats/visits/monthly")]
    [InlineData(nameof(AdminController.GetDoctorWorkload), typeof(HttpGetAttribute), "stats/doctors/workload")]
    [InlineData(nameof(AdminController.GetMessages), typeof(HttpGetAttribute), "messages")]
    [InlineData(nameof(AdminController.GetMessageById), typeof(HttpGetAttribute), "messages/{id:int}")]
    [InlineData(nameof(AdminController.SetMessageReadStatus), typeof(HttpPatchAttribute), "messages/{id:int}/read")]
    [InlineData(nameof(AdminController.DeleteMessage), typeof(HttpDeleteAttribute), "messages/{id:int}")]
    public void AdminController_ExposesExpectedEndpoints(
        string methodName,
        Type httpAttributeType,
        string expectedTemplate)
    {
        var method = typeof(AdminController).GetMethod(methodName);
        Assert.NotNull(method);

        var httpAttr = method!.GetCustomAttribute(httpAttributeType, inherit: true) as HttpMethodAttribute;
        Assert.NotNull(httpAttr);
        Assert.Equal(expectedTemplate, httpAttr!.Template);
    }
}

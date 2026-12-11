using Microsoft.AspNetCore.Authorization;
using UI.SmartCFS.API.Controllers;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class ApiAuthorizationPolicyTests
{
    [Theory]
    [InlineData(typeof(MasterDataController))]
    [InlineData(typeof(InboundController))]
    [InlineData(typeof(InventoryController))]
    [InlineData(typeof(InventoryCountsController))]
    [InlineData(typeof(InspectionController))]
    [InlineData(typeof(OutboundController))]
    [InlineData(typeof(DocumentsController))]
    [InlineData(typeof(BillingController))]
    [InlineData(typeof(AIController))]
    public void OperationalControllersRequireAnAuthenticatedOperationalRole(Type controllerType)
    {
        var authorize = Assert.Single(controllerType.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>());

        Assert.Equal("ADMIN,MANAGER,STAFF", authorize.Roles);
    }

    [Fact]
    public void AuditControllerIsAdminOnly()
    {
        var authorize = Assert.Single(typeof(AuditController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>());

        Assert.Equal("ADMIN", authorize.Roles);
    }

    [Fact]
    public void IdentityManagementControllerIsAdminOnly()
    {
        var authorize = Assert.Single(typeof(IdentityManagementController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>());

        Assert.Equal("ADMIN", authorize.Roles);
    }

    [Fact]
    public void AuthenticationControllerRemainsPublicForLoginAndRegistration()
    {
        Assert.Empty(typeof(AuthController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));
    }
}

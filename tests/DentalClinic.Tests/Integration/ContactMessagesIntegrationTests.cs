using System.Net;
using System.Net.Http.Json;
using DentalClinic.Web.DTOs;
using Xunit;

namespace DentalClinic.Tests.Integration;

public sealed class ContactMessagesIntegrationTests
{
    [Fact]
    public async Task PostContact_AllowsAnonymous_CreatesUnreadMessage_AndReturns201()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/contact", new
        {
            fullName = "Nadia Samir",
            email = "nadia@example.test",
            phone = "01012345678",
            subject = "Braces consultation",
            message = "Hello, I would like to ask about orthodontic consultation hours."
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ContactMessageResponse>();
        Assert.NotNull(created);
        Assert.True(created!.ContactMessageId > 0);
        Assert.Equal("Nadia Samir", created.FullName);
        Assert.Equal("nadia@example.test", created.Email);
        Assert.False(created.IsRead);
    }

    [Fact]
    public async Task PostContact_Returns400WithErrors_WhenInvalid()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/contact", new
        {
            fullName = "",
            email = "not-an-email",
            message = "short"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("message", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("errors", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AdminMessagesEndpoints_Return401ForAnonymous_And403ForNonAdmin()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonClient = factory.CreateAnonymousClient();
        using var staffClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.StaffEmail,
            CustomWebApplicationFactory.StaffPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/admin/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/admin/messages/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PatchAsJsonAsync("/api/admin/messages/1/read", new { isRead = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.DeleteAsync("/api/admin/messages/1")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/admin/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/admin/messages/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.PatchAsJsonAsync("/api/admin/messages/1/read", new { isRead = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.DeleteAsync("/api/admin/messages/1")).StatusCode);
    }

    [Fact]
    public async Task AdminMessages_FullLifecycle_FilterSearchPaginateViewToggleReadAndDelete()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonClient = factory.CreateAnonymousClient();

        // Submit 3 messages publicly
        var m1 = await (await anonClient.PostAsJsonAsync("/api/contact", new
        {
            fullName = "Ahmed Hassan",
            email = "ahmed@example.test",
            subject = "Cleaning appointment",
            message = "Can I book a teeth cleaning session next week?"
        })).Content.ReadFromJsonAsync<ContactMessageResponse>();

        var m2 = await (await anonClient.PostAsJsonAsync("/api/contact", new
        {
            fullName = "Salma Adel",
            email = "salma@example.test",
            subject = "Whitening cost",
            message = "Please share details about teeth whitening packages."
        })).Content.ReadFromJsonAsync<ContactMessageResponse>();

        var m3 = await (await anonClient.PostAsJsonAsync("/api/contact", new
        {
            fullName = "Omar Tarek",
            email = "omar@example.test",
            subject = "Clinic location",
            message = "Is there parking near the Nasr City branch?"
        })).Content.ReadFromJsonAsync<ContactMessageResponse>();

        Assert.NotNull(m1);
        Assert.NotNull(m2);
        Assert.NotNull(m3);

        using var adminClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.AdminEmail,
            CustomWebApplicationFactory.AdminPassword);

        // Pagination
        var page1 = await adminClient.GetFromJsonAsync<PagedResult<ContactMessageResponse>>("/api/admin/messages?page=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(3, page1!.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);

        // Search
        var searchResult = await adminClient.GetFromJsonAsync<PagedResult<ContactMessageResponse>>("/api/admin/messages?search=whitening");
        Assert.NotNull(searchResult);
        var found = Assert.Single(searchResult!.Items);
        Assert.Equal(m2!.ContactMessageId, found.ContactMessageId);

        // Get by ID
        var detail = await adminClient.GetFromJsonAsync<ContactMessageResponse>($"/api/admin/messages/{m1!.ContactMessageId}");
        Assert.NotNull(detail);
        Assert.False(detail!.IsRead);

        // Mark as read
        var readResp = await adminClient.PatchAsJsonAsync($"/api/admin/messages/{m1.ContactMessageId}/read", new { isRead = true });
        Assert.Equal(HttpStatusCode.OK, readResp.StatusCode);
        var updatedRead = await readResp.Content.ReadFromJsonAsync<ContactMessageResponse>();
        Assert.True(updatedRead!.IsRead);

        // Filter unread -> 2 remain
        var unreadList = await adminClient.GetFromJsonAsync<PagedResult<ContactMessageResponse>>("/api/admin/messages?isRead=false");
        Assert.Equal(2, unreadList!.TotalCount);

        // Mark back as unread -> 3 unread
        var unreadResp = await adminClient.PatchAsJsonAsync($"/api/admin/messages/{m1.ContactMessageId}/read", new { isRead = false });
        Assert.Equal(HttpStatusCode.OK, unreadResp.StatusCode);
        var unreadCheck = await adminClient.GetFromJsonAsync<PagedResult<ContactMessageResponse>>("/api/admin/messages?isRead=false");
        Assert.Equal(3, unreadCheck!.TotalCount);

        // Delete
        var deleteResp = await adminClient.DeleteAsync($"/api/admin/messages/{m3!.ContactMessageId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Verify gone
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/api/admin/messages/{m3.ContactMessageId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.DeleteAsync($"/api/admin/messages/{m3.ContactMessageId}")).StatusCode);
    }
}

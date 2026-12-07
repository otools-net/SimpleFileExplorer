using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Webhooks;

namespace Otools.Net.Sfe.Api.Endpoints.Webhooks;

/// <summary>
/// The webhooks of the current space (agents/docs/features/webhooks.md), for those who manage them
/// (<c>webhooks.manage</c>): listed, made, changed, removed, given a new secret, tested, and their last messages.
/// </summary>
public static class WebhookEndpoints
{
    private const string CreateDescription = """
        Makes a webhook of the current space and answers its signing secret (`whsec_…`): the only time it is given.
        Each message is a JSON `POST` signed as the Standard Webhooks specification says: headers `webhook-id`,
        `webhook-timestamp` and `webhook-signature` (`v1,` and the base64 HMAC-SHA256 of `{id}.{timestamp}.{body}`
        with the secret's key, the base64 after `whsec_`). The address must be https (http too where the server may
        call its own network), on a host the server's administrators allow, and not on the server's own computer or
        network unless they allow it.
        """;

    /// <summary>Maps the webhooks' routes (<c>/webhooks</c>).</summary>
    public static RouteGroupBuilder MapWebhookEndpoints(this RouteGroupBuilder api)
    {
        var hooks = api.MapGroup("/webhooks").WithTags("Webhooks").RequireRight(Rights.ManageWebhooks);
        hooks.MapGet("/", ListAsync).WithName("GetWebhooks").WithSummary("The webhooks of the space.");
        hooks
            .MapPost("/", CreateAsync)
            .WithName("CreateWebhook")
            .WithSummary("Makes a webhook and answers its secret, this once.")
            .WithDescription(CreateDescription);
        hooks.MapPut("/{id:int}", UpdateAsync).WithName("UpdateWebhook").WithSummary("Changes a webhook.");
        hooks.MapDelete("/{id:int}", DeleteAsync).WithName("DeleteWebhook").WithSummary("Removes a webhook.");
        hooks
            .MapPost("/{id:int}/secret", NewSecretAsync)
            .WithName("RenewWebhookSecret")
            .WithSummary("Gives a webhook a new secret, answered this once; the old one stops signing at once.");
        hooks
            .MapPost("/{id:int}/test", TestAsync)
            .WithName("TestWebhook")
            .WithSummary("Queues a test message to a webhook, even turned off (event `webhook.test`).");
        hooks
            .MapGet("/{id:int}/deliveries", DeliveriesAsync)
            .WithName("GetWebhookDeliveries")
            .WithSummary("The last messages of a webhook, newest first: waiting, delivered or failed.");
        return api;
    }

    private static async Task<Ok<WebhookList>> ListAsync(
        [AsParameters] WebhookServices services,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        var hooks = await services.Store.ListAsync(state.TenantId, cancellationToken);
        var plainHttp = services.Settings.ServerLevel().Connections.AllowPrivateAddresses;
        return TypedResults.Ok(new WebhookList(hooks, WebhookEvents.All, plainHttp));
    }

    private static async Task<Results<Created<WebhookCreated>, ProblemHttpResult>> CreateAsync(
        [AsParameters] WebhookServices services,
        WebhookInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        try
        {
            var created = await services.Store.CreateAsync(state.TenantId, state.User?.Id, input, cancellationToken);
            Log(services, "made", created.Webhook, state);
            return TypedResults.Created(ApiRoutes.Location($"webhooks/{created.Webhook.Id}"), created);
        }
        catch (WebhookRefusedException refused)
        {
            return Refused(refused);
        }
    }

    private static async Task<Results<Ok<WebhookInfo>, NotFound, ProblemHttpResult>> UpdateAsync(
        [AsParameters] WebhookServices services,
        int id,
        WebhookInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        try
        {
            var hook = await services.Store.UpdateAsync(state.TenantId, id, input, cancellationToken);
            if (hook is null)
                return TypedResults.NotFound();
            Log(services, "changed", hook, state);
            return TypedResults.Ok(hook);
        }
        catch (WebhookRefusedException refused)
        {
            return Refused(refused);
        }
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        [AsParameters] WebhookServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        return await services.Store.DeleteAsync(state.TenantId, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<WebhookSecret>, NotFound>> NewSecretAsync(
        [AsParameters] WebhookServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        return await services.Store.NewSecretAsync(state.TenantId, id, cancellationToken) is { } secret
            ? TypedResults.Ok(new WebhookSecret(secret))
            : TypedResults.NotFound();
    }

    private static async Task<Results<Accepted<WebhookTestQueued>, NotFound>> TestAsync(
        [AsParameters] WebhookServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        return await services.Outbox.QueueTestAsync(state.TenantId, id, cancellationToken) is { } delivery
            ? TypedResults.Accepted(ApiRoutes.Location($"webhooks/{id}/deliveries"), new WebhookTestQueued(delivery))
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<IReadOnlyList<WebhookDeliveryInfo>>, NotFound>> DeliveriesAsync(
        [AsParameters] WebhookServices services,
        int id,
        CancellationToken cancellationToken
    )
    {
        var state = await services.Current.GetAsync();
        return await services.Store.DeliveriesAsync(state.TenantId, id, cancellationToken) is { } deliveries
            ? TypedResults.Ok(deliveries)
            : TypedResults.NotFound();
    }

    private static ProblemHttpResult Refused(WebhookRefusedException refused) =>
        TypedResults.Problem(refused.Message, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>Where the space's events go is logged: the server calls that address with them.</summary>
    private static void Log(WebhookServices services, string what, WebhookInfo hook, AccessState state) =>
        services
            .Loggers.CreateLogger(typeof(WebhookEndpoints))
            .LogSecurityWarning(
                "Webhooks: webhook #{Id} {What} by {Actor}, calling {Host} for {Events}",
                hook.Id,
                what,
                state.User?.UserName,
                new Uri(hook.Url).IdnHost,
                string.Join(", ", hook.Events)
            );
}

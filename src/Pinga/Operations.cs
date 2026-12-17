namespace Pinga;

/// <summary>Uma operação do contrato: método, path e se aceita <c>Idempotency-Key</c>.</summary>
/// <param name="Method">Método HTTP.</param>
/// <param name="Path">Path do contrato, com <c>{param}</c> no lugar dos parâmetros.</param>
/// <param name="Idempotent">
/// A operação aceita <c>Idempotency-Key</c>. O SDK manda a chave (a do chamador ou uma gerada) e,
/// por isso, pode retentar a escrita com segurança.
/// </param>
internal sealed record OperationSpec(string Method, string Path, bool Idempotent);

/// <summary>
/// Registro das operações do contrato que o SDK cobre, pelo <c>operationId</c> do openapi-public.json.
/// </summary>
/// <remarks>
/// Todo método de recurso chama <c>RequestAsync&lt;T&gt;("operationId", ...)</c> ou
/// <c>Paginate&lt;T&gt;("operationId", ...)</c> com uma chave daqui. O gate de cobertura
/// (tools/Pinga.CoverageGate) confere método, path e <c>Idempotency-Key</c> de cada entrada contra o
/// contrato, e confere que cada entrada é usada. Mesmo registro do SDK TypeScript (src/operations.ts).
/// </remarks>
internal static class Operations
{
    public static readonly IReadOnlyDictionary<string, OperationSpec> All = new Dictionary<string, OperationSpec>
    {
        // Envio
        ["sendEmail"] = new("POST", "/v1/emails", true),
        ["validateEmail"] = new("POST", "/v1/emails/validate", false),

        // Tipos de notificação
        ["createNotificationType"] = new("POST", "/v1/notifications", true),
        ["listNotificationTypes"] = new("GET", "/v1/notifications", false),
        ["getNotificationType"] = new("GET", "/v1/notifications/{slug}", false),
        ["updateNotificationType"] = new("PUT", "/v1/notifications/{slug}", true),
        ["deleteNotificationType"] = new("DELETE", "/v1/notifications/{slug}", false),
        ["triggerNotification"] = new("POST", "/v1/notifications/{slug}/trigger", true),

        // Templates
        ["createTemplate"] = new("POST", "/v1/templates", true),
        ["listTemplates"] = new("GET", "/v1/templates", false),
        ["getTemplate"] = new("GET", "/v1/templates/{id}", false),
        ["updateTemplate"] = new("PUT", "/v1/templates/{id}", true),
        ["deleteTemplate"] = new("DELETE", "/v1/templates/{id}", false),
        ["getTemplateBySlug"] = new("GET", "/v1/templates/by-slug/{slug}", false),
        ["listTemplateVersions"] = new("GET", "/v1/templates/{id}/versions", false),
        ["publishTemplate"] = new("POST", "/v1/templates/{id}/publish", true),
        ["discardTemplateDraft"] = new("DELETE", "/v1/templates/{id}/draft", false),
        ["archiveTemplate"] = new("POST", "/v1/templates/{id}/archive", false),
        ["unarchiveTemplate"] = new("POST", "/v1/templates/{id}/unarchive", false),
        ["getTemplateDeletionPreflight"] = new("GET", "/v1/templates/{id}/deletion-preflight", false),
        ["previewTemplate"] = new("POST", "/v1/templates/{id}/preview", false),
        ["diffTemplateVersion"] = new("GET", "/v1/templates/{id}/versions/{n}/diff", false),
        ["restoreTemplateVersion"] = new("POST", "/v1/templates/{id}/versions/{n}/restore", true),
        ["exportTemplate"] = new("GET", "/v1/templates/{id}/export", false),
        ["exportTemplateVersion"] = new("GET", "/v1/templates/{id}/versions/{n}/export", false),
        ["importTemplate"] = new("POST", "/v1/templates/import", true),

        // Entregas
        ["listDeliveries"] = new("GET", "/v1/deliveries", false),
        ["getDelivery"] = new("GET", "/v1/deliveries/{id}", false),
        ["resendDelivery"] = new("POST", "/v1/deliveries/{id}/resend", true),
        ["listDeliveryWebhookAttempts"] = new("GET", "/v1/deliveries/{id}/webhook-attempts", false),

        // Webhooks
        ["createWebhook"] = new("POST", "/v1/webhooks", false),
        ["listWebhooks"] = new("GET", "/v1/webhooks", false),
        ["getWebhook"] = new("GET", "/v1/webhooks/{id}", false),
        ["updateWebhook"] = new("PUT", "/v1/webhooks/{id}", false),
        ["deleteWebhook"] = new("DELETE", "/v1/webhooks/{id}", false),
        ["rotateWebhookSecret"] = new("POST", "/v1/webhooks/{id}/rotate-secret", false),
        ["testWebhook"] = new("POST", "/v1/webhooks/{id}/test", false),
        ["listWebhookAttempts"] = new("GET", "/v1/webhooks/{id}/attempts", false),
        ["reactivateWebhook"] = new("POST", "/v1/webhooks/{id}/reactivate", false),
        ["replayFailedWebhookAttempts"] = new("POST", "/v1/webhooks/{id}/replay-failed", false),

        // Supressões
        ["createSuppression"] = new("POST", "/v1/suppressions", false),
        ["listSuppressions"] = new("GET", "/v1/suppressions", false),
        ["deleteSuppression"] = new("DELETE", "/v1/suppressions/{email}", false),
    };
}

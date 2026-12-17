namespace Pinga;

/// <summary>Base dos recursos: guarda o transporte e monta os argumentos.</summary>
public abstract class Resource
{
    private protected Resource(HttpCore http) => Http = http;

    private protected HttpCore Http { get; }

    private protected static IReadOnlyDictionary<string, object> P(string name, object value) => new Dictionary<string, object> { [name] = value };

    private protected static IReadOnlyDictionary<string, object> P(string name, object value, string name2, object value2) =>
        new Dictionary<string, object> { [name] = value, [name2] = value2 };
}

/// <summary>Envio de email.</summary>
public sealed class EmailsResource : Resource
{
    internal EmailsResource(HttpCore http) : base(http) { }

    /// <summary>
    /// Enfileira um envio: HTML direto (<c>Html</c>/<c>Text</c> + <c>Subject</c>) ou por template (<c>Template</c> +
    /// <c>Variables</c>). Responde 202 com o <c>DeliveryId</c>; acompanhe a entrega por <c>Deliveries.GetAsync</c>.
    /// </summary>
    public Task<SendEmailResponse> SendAsync(SendEmailRequest request, SendEmailOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<SendEmailResponse>("sendEmail", new CallArgs { Body = request, Query = new { test = options?.Test }, Options = options }, cancellationToken);

    /// <summary>
    /// Confere se um endereço pode receber email, com as mesmas regras que o envio aplica. Não grava nada e não
    /// envia nada: serve para validar o email no cadastro, antes do primeiro envio.
    /// </summary>
    /// <remarks>
    /// Endereço recusável não é erro: a resposta é 200 com <c>Result</c> <c>undeliverable</c> e o motivo em
    /// <c>Reason</c>. <see cref="PingaException"/> fica para a requisição malformada (422, ex.: email vazio) e para
    /// as falhas comuns (401, 403, 429). A resposta não revela se o endereço está suprimido.
    /// </remarks>
    public Task<EmailValidation> ValidateAsync(string email, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<EmailValidation>("validateEmail", new CallArgs { Body = new ValidateEmailRequest { Email = email }, Options = options }, cancellationToken);
}

/// <summary>Tipos de notificação: um evento do seu produto (ex.: "Cliente resgatou brinde") ligado a um template.</summary>
public sealed class NotificationsResource : Resource
{
    internal NotificationsResource(HttpCore http) : base(http) { }

    public Task<NotificationType> CreateAsync(CreateNotificationTypeRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<NotificationType>("createNotificationType", new CallArgs { Body = request, Options = options }, cancellationToken);

    public PageEnumerable<NotificationType> List(ListNotificationTypesParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<NotificationType>("listNotificationTypes", new CallArgs { Query = parameters, Options = options });

    public Task<NotificationType> GetAsync(string slug, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<NotificationType>("getNotificationType", new CallArgs { Path = P("slug", slug), Options = options }, cancellationToken);

    public Task<NotificationType> UpdateAsync(string slug, UpdateNotificationTypeRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<NotificationType>("updateNotificationType", new CallArgs { Path = P("slug", slug), Body = request, Options = options }, cancellationToken);

    public Task DeleteAsync(string slug, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync("deleteNotificationType", new CallArgs { Path = P("slug", slug), Options = options }, cancellationToken);

    /// <summary>Dispara o tipo de notificação para um destinatário. Responde 202 com as entregas criadas.</summary>
    public Task<TriggerNotificationResponse> TriggerAsync(string slug, TriggerNotificationRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<TriggerNotificationResponse>("triggerNotification", new CallArgs { Path = P("slug", slug), Body = request, Options = options }, cancellationToken);
}

/// <summary>
/// Templates. Criar já publica a versão 1; <c>UpdateAsync</c> grava um rascunho e <c>PublishAsync</c> o promove à
/// próxima versão. Versões publicadas são imutáveis.
/// </summary>
public sealed class TemplatesResource : Resource
{
    internal TemplatesResource(HttpCore http) : base(http) { }

    public Task<Template> CreateAsync(CreateTemplateRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("createTemplate", new CallArgs { Body = request, Options = options }, cancellationToken);

    public PageEnumerable<TemplateListItem> List(ListTemplatesParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<TemplateListItem>("listTemplates", new CallArgs { Query = parameters, Options = options });

    public Task<Template> GetAsync(string id, GetTemplateParams? parameters = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("getTemplate", new CallArgs { Path = P("id", id), Query = parameters, Options = options }, cancellationToken);

    public Task<Template> GetBySlugAsync(string slug, GetTemplateParams? parameters = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("getTemplateBySlug", new CallArgs { Path = P("slug", slug), Query = parameters, Options = options }, cancellationToken);

    /// <summary>Grava um rascunho. Para valer nos envios, publique com <c>PublishAsync</c>.</summary>
    public Task<Template> UpdateAsync(string id, UpdateTemplateRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("updateTemplate", new CallArgs { Path = P("id", id), Body = request, Options = options }, cancellationToken);

    public Task DeleteAsync(string id, DeleteTemplateRequest? request = null, DeleteTemplateOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync("deleteTemplate", new CallArgs { Path = P("id", id), Query = new { force = options?.Force }, Body = request, Options = options }, cancellationToken);

    /// <summary>O que impede a exclusão agora, antes de tentar.</summary>
    public Task<TemplateDeletionPreflight> DeletionPreflightAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<TemplateDeletionPreflight>("getTemplateDeletionPreflight", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    public PageEnumerable<TemplateVersion> ListVersions(string id, ListTemplateVersionsParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<TemplateVersion>("listTemplateVersions", new CallArgs { Path = P("id", id), Query = parameters, Options = options });

    /// <summary>Promove o rascunho à próxima versão publicada.</summary>
    public Task<Template> PublishAsync(string id, PublishTemplateRequest? request = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("publishTemplate", new CallArgs { Path = P("id", id), Body = request, Options = options }, cancellationToken);

    public Task DiscardDraftAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync("discardTemplateDraft", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    public Task<Template> ArchiveAsync(string id, ArchiveTemplateRequest? request = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("archiveTemplate", new CallArgs { Path = P("id", id), Body = request, Options = options }, cancellationToken);

    public Task<Template> UnarchiveAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Template>("unarchiveTemplate", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    public Task<PreviewTemplateResponse> PreviewAsync(string id, PreviewTemplateRequest? request = null, PreviewTemplateOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<PreviewTemplateResponse>("previewTemplate", new CallArgs
        {
            Path = P("id", id),
            Query = new { version = options?.Version, use_draft = options?.UseDraft },
            Body = request ?? new PreviewTemplateRequest(),
            Options = options,
        }, cancellationToken);

    public Task<DiffTemplateVersionResponse> DiffVersionAsync(string id, int version, DiffTemplateVersionParams? parameters = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<DiffTemplateVersionResponse>("diffTemplateVersion", new CallArgs { Path = P("id", id, "n", version), Query = parameters, Options = options }, cancellationToken);

    /// <summary>Publica uma cópia de uma versão antiga como a próxima versão.</summary>
    public Task<RestoreTemplateVersionResponse> RestoreVersionAsync(string id, int version, RestoreTemplateVersionRequest? request = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<RestoreTemplateVersionResponse>("restoreTemplateVersion", new CallArgs { Path = P("id", id, "n", version), Body = request, Options = options }, cancellationToken);

    /// <summary>Exporta a versão ativa num envelope que <c>ImportAsync</c> aceita de volta.</summary>
    public Task<TemplateExport> ExportAsync(string id, ExportTemplateParams? parameters = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<TemplateExport>("exportTemplate", new CallArgs { Path = P("id", id), Query = parameters, Options = options }, cancellationToken);

    public Task<TemplateExport> ExportVersionAsync(string id, int version, ExportTemplateParams? parameters = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<TemplateExport>("exportTemplateVersion", new CallArgs { Path = P("id", id, "n", version), Query = parameters, Options = options }, cancellationToken);

    public Task<ImportTemplateResponse> ImportAsync(TemplateExport envelope, ImportTemplateOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<ImportTemplateResponse>("importTemplate", new CallArgs { Query = new { slug = options?.Slug, name = options?.Name }, Body = envelope, Options = options }, cancellationToken);
}

/// <summary>Entregas: cada envio aceito, com status e linha do tempo de eventos.</summary>
public sealed class DeliveriesResource : Resource
{
    internal DeliveriesResource(HttpCore http) : base(http) { }

    public PageEnumerable<DeliveryListItem> List(ListDeliveriesParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<DeliveryListItem>("listDeliveries", new CallArgs { Query = parameters, Options = options });

    public Task<Delivery> GetAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Delivery>("getDelivery", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    /// <summary>Reenvia a entrega como uma nova, opcionalmente para outro destinatário.</summary>
    public Task<ResendDeliveryResponse> ResendAsync(string id, ResendDeliveryRequest? request = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<ResendDeliveryResponse>("resendDelivery", new CallArgs { Path = P("id", id), Body = request, Options = options }, cancellationToken);

    public PageEnumerable<WebhookAttempt> ListWebhookAttempts(string id, ListDeliveryWebhookAttemptsParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<WebhookAttempt>("listDeliveryWebhookAttempts", new CallArgs { Path = P("id", id), Query = parameters, Options = options });
}

/// <summary>Webhooks de saída: a Pinga chama o seu endpoint a cada evento de entrega.</summary>
public sealed class WebhooksResource : Resource
{
    internal WebhooksResource(HttpCore http) : base(http) { }

    /// <summary>Cria o webhook. O <c>Secret</c> vem em texto puro só nesta resposta: guarde-o.</summary>
    public Task<WebhookWithSecret> CreateAsync(CreateWebhookRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<WebhookWithSecret>("createWebhook", new CallArgs { Body = request, Options = options }, cancellationToken);

    public PageEnumerable<Webhook> List(ListWebhooksParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<Webhook>("listWebhooks", new CallArgs { Query = parameters, Options = options });

    public Task<WebhookDetail> GetAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<WebhookDetail>("getWebhook", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    public Task<Webhook> UpdateAsync(string id, UpdateWebhookRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Webhook>("updateWebhook", new CallArgs { Path = P("id", id), Body = request, Options = options }, cancellationToken);

    public Task DeleteAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync("deleteWebhook", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    /// <summary>
    /// Gera um segredo novo, que passa a valer na próxima entrega, sem janela de graça. Aceite os dois segredos por
    /// alguns minutos (<c>PingaWebhook.ConstructEvent(payload, signature, [novo, antigo])</c>).
    /// </summary>
    public Task<WebhookWithSecret> RotateSecretAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<WebhookWithSecret>("rotateWebhookSecret", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    /// <summary>Dispara um evento <c>test</c>, assinado como os reais.</summary>
    public Task<TestWebhookResponse> TestAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<TestWebhookResponse>("testWebhook", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    public PageEnumerable<WebhookAttempt> ListAttempts(string id, ListWebhookAttemptsParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<WebhookAttempt>("listWebhookAttempts", new CallArgs { Path = P("id", id), Query = parameters, Options = options });

    /// <summary>Reativa um webhook desativado por falhas seguidas.</summary>
    public Task<Webhook> ReactivateAsync(string id, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Webhook>("reactivateWebhook", new CallArgs { Path = P("id", id), Options = options }, cancellationToken);

    /// <summary>Reenfileira as tentativas que esgotaram as retentativas.</summary>
    public Task<ReplayFailedWebhookAttemptsResponse> ReplayFailedAsync(string id, ReplayFailedWebhookAttemptsParams? parameters = null, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<ReplayFailedWebhookAttemptsResponse>("replayFailedWebhookAttempts", new CallArgs { Path = P("id", id), Query = parameters, Options = options }, cancellationToken);

    /// <summary>Atalho para <see cref="PingaWebhook.Verify(string, string?, IReadOnlyCollection{string}, TimeSpan?, DateTimeOffset?)"/>. Não chama a API.</summary>
    public bool VerifySignature(string payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null) =>
        PingaWebhook.Verify(payload, signature, secrets, tolerance);

    /// <summary>Atalho para <see cref="PingaWebhook.ConstructEvent(string, string?, IReadOnlyCollection{string}, TimeSpan?, DateTimeOffset?)"/>. Não chama a API.</summary>
    public WebhookEvent ConstructEvent(string payload, string? signature, IReadOnlyCollection<string> secrets, TimeSpan? tolerance = null) =>
        PingaWebhook.ConstructEvent(payload, signature, secrets, tolerance);
}

/// <summary>Supressões: endereços que não recebem mais nada (bounce, reclamação ou bloqueio manual).</summary>
public sealed class SuppressionsResource : Resource
{
    internal SuppressionsResource(HttpCore http) : base(http) { }

    /// <summary>Suprime um endereço. Responde 200 se ele já estava suprimido.</summary>
    public Task<Suppression> CreateAsync(CreateSuppressionRequest request, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync<Suppression>("createSuppression", new CallArgs { Body = request, Options = options }, cancellationToken);

    public PageEnumerable<Suppression> List(ListSuppressionsParams? parameters = null, RequestOptions? options = null) =>
        Http.Paginate<Suppression>("listSuppressions", new CallArgs { Query = parameters, Options = options });

    public Task DeleteAsync(string email, RequestOptions? options = null, CancellationToken cancellationToken = default) =>
        Http.RequestAsync("deleteSuppression", new CallArgs { Path = P("email", email), Options = options }, cancellationToken);
}

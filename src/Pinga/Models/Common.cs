namespace Pinga;

/// <summary>Destinatário por email (<c>{ email, name }</c>).</summary>
public sealed class EmailAddress : PingaObject
{
    public EmailAddress() { }
    public EmailAddress(string email, string? name = null) { Email = email; Name = name; }
    public string Email { get; set; } = "";
    public string? Name { get; set; }
}

/// <summary>Endereço de remetente ou destinatário no envio com HTML direto (<c>{ address, name }</c>).</summary>
public sealed class MailAddress : PingaObject
{
    public MailAddress() { }
    public MailAddress(string address, string? name = null) { Address = address; Name = name; }
    public string Address { get; set; } = "";
    public string? Name { get; set; }
}

/// <summary>Parâmetros comuns de listagem por cursor.</summary>
public class ListParams
{
    /// <summary>Cursor opaco de uma página anterior (<c>next_cursor</c>).</summary>
    public string? Cursor { get; set; }
    public int? Limit { get; set; }
}

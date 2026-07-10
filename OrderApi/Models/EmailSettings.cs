namespace OrderApi.Models;

public class EmailSettings
{
    public string EmailAddress { get; set; } = string.Empty;
    public string EmailUserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public bool EnableSsl { get; set; }
    public int Port { get; set; } = 25;
    public string DisplayName { get; set; } = "Order Dashboard";
}

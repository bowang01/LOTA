namespace LOTAWeb;

internal sealed class VisitorSession
{
    public const string Scheme = "LOTA.Visitor";
    public bool Active { get; set; }
}

internal sealed class VisitorGate
{
    private readonly SemaphoreSlim gate = new(1);
    public bool Ready { get; set; }
    public Task<bool> TryEnterAsync(CancellationToken token) => gate.WaitAsync(TimeSpan.FromSeconds(10), token);
    public Task EnterAsync(CancellationToken token) => gate.WaitAsync(token);
    public void Exit() => gate.Release();
}

internal sealed class VisitorEmailSender : Microsoft.AspNetCore.Identity.UI.Services.IEmailSender
{
    public Task SendEmailAsync(string email, string subject, string htmlMessage) => Task.CompletedTask;
}

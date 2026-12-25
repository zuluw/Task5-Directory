namespace Task5.Services;

public class EmailService
{
    private readonly ILogger<EmailService> _logger;

    public EmailService(ILogger<EmailService> logger)
    {
        _logger = logger;
    }

    public void QueueConfirmationEmail(string email, string fullName, string verificationUrl)
    {
        _ = Task.Run(() =>
        {
            _logger.LogInformation("Confirmation email queued for {FullName} ({Email}): {Url}", fullName, email, verificationUrl);
        });
    }

    public void QueuePasswordResetEmail(string email, string fullName, string resetUrl)
    {
        _ = Task.Run(() =>
        {
            _logger.LogInformation("Password reset email queued for {FullName} ({Email}): {Url}", fullName, email, resetUrl);
        });
    }
}

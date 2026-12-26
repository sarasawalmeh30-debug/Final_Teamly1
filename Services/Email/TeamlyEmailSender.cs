using MailKit;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Models;
using System.Net.Mail;


using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;

namespace TEAMLY.Web.Services;

public sealed class TeamlyEmailSender(
    TeamlyDbContext db,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<TeamlyEmailSender> logger)
{
    private string? SenderAddress => configuration["AccountEmail:From"];
    private string? AppPassword => configuration["AccountEmail:AppPassword"]?.Replace(" ", "");

    private async Task DeliverAsync(MailMessage message, string from, string password, CancellationToken cancellationToken)
    {
        using var mime = MimeKit.MimeMessage.CreateFromMailMessage(message);
        // Marks the design pictures as part of the page, so mail apps do not treat them as attached files.
        foreach (var picture in mime.BodyParts.OfType<MimeKit.MimePart>().Where(x => x.ContentType.IsMimeType("image", "*")))
            picture.ContentDisposition = new MimeKit.ContentDisposition(MimeKit.ContentDisposition.Inline)
            {
                FileName = EmailLayout.Pictures.FirstOrDefault(x => x.Id == picture.ContentId).File
            };
        using var smtp = new MailKit.Net.Smtp.SmtpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await smtp.ConnectAsync("smtp.gmail.com", 465, MailKit.Security.SecureSocketOptions.SslOnConnect, timeout.Token);
        await smtp.AuthenticateAsync(from, password, timeout.Token);
        await smtp.SendAsync(mime, timeout.Token);
        logger.LogInformation("Gmail accepted TEAMLY message {MessageId}.", mime.MessageId);
    }

    /// <summary>One message with the shared design, its pictures and a plain text copy.</summary>
    private MailMessage Compose(string from, string recipient, string subject, string html)
    {
        var message = new MailMessage
        {
            From = new MailAddress(from, "TEAMLY"), Subject = subject.ReplaceLineEndings(" "),
            SubjectEncoding = System.Text.Encoding.UTF8
        };
        message.To.Add(new MailAddress(recipient));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(EmailLayout.PlainText(html), System.Text.Encoding.UTF8, "text/plain"));
        var view = AlternateView.CreateAlternateViewFromString(html, System.Text.Encoding.UTF8, "text/html");
        foreach (var (id, file) in EmailLayout.Pictures)
            view.LinkedResources.Add(new LinkedResource(Path.Combine(environment.WebRootPath, "img", file), "image/jpeg")
            {
                ContentId = id, TransferEncoding = System.Net.Mime.TransferEncoding.Base64
            });
        message.AlternateViews.Add(view);
        return message;
    }

    public async Task<bool> SendUpdate(Notification notice, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(SenderAddress) || string.IsNullOrWhiteSpace(AppPassword)
            || string.IsNullOrWhiteSpace(notice.User.Email) || (!notice.User.EmailConfirmed && notice.Kind != Notification.ReviewEmail)) return false;
        try
        {
            var url = configuration["AccountEmail:PublicBaseUrl"]?.TrimEnd('/') + notice.Link;
            var decision = notice.Kind == Notification.ReviewEmail;
            var action = decision ? "تسجيل الدخول إلى TEAMLY" : "View details in TEAMLY";
            using var message = Compose(SenderAddress, notice.User.Email, "TEAMLY · " + notice.Title,
                EmailLayout.Page(decision, decision ? "طلب انضمامك" : "Update", notice.Title,
                    EmailLayout.Text(notice.Body) + EmailLayout.Button(url, action)));
            await DeliverAsync(message, SenderAddress, AppPassword, ct);
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Email delivery failed for notice {Id}", notice.Id);
            return false;
        }
    }

    /// <summary>Emails an admin's answer to a contact message, with the original message below it. Returns null when Gmail took it, or the reason it was not sent.</summary>
    public async Task<string?> SendContactReplyAsync(ContactMessage contact, string reply, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(SenderAddress) || string.IsNullOrWhiteSpace(AppPassword))
            return "The TEAMLY email is not set up on this computer. Add its Gmail app password, restart the project and try again.";
        var arabic = EmailLayout.IsArabic(reply);
        try
        {
            using var message = Compose(SenderAddress, contact.Email, "Re: " + contact.Subject + " · TEAMLY",
                EmailLayout.Page(arabic, arabic ? "تواصل معنا" : "Contact Us", arabic ? "ردّنا على رسالتك" : "Our reply to your message",
                    EmailLayout.Text(reply) + EmailLayout.Panel(arabic ? "رسالتك" : "Your message", contact.Body)));
            await DeliverAsync(message, SenderAddress, AppPassword, ct);
            return null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "The reply to contact message {Id} was not sent.", contact.Id);
            return ex switch
            {
                MailKit.Security.AuthenticationException => "Gmail did not accept the app password. Create a new one, save it and restart the project.",
                MailKit.Net.Smtp.SmtpCommandException or FormatException => "Gmail refused to send to this email address. Check that it is correct.",
                System.Net.Sockets.SocketException or IOException or OperationCanceledException or MailKit.Security.SslHandshakeException
                    => "Could not connect to Gmail. Check the internet connection or antivirus and try again.",
                _ => "The email could not be sent. Check the email settings and try again."
            };
        }
    }

    public Task<bool> SendRegistrationAsync(string recipient, string displayName, string code) => SendCodeAsync(recipient, displayName, code, false);
    public Task<bool> SendResetCodeAsync(string recipient, string displayName, string code) => SendCodeAsync(recipient, displayName, code, true);
    private async Task<bool> SendCodeAsync(string recipient, string displayName, string code, bool reset)
    {
        var from = SenderAddress;
        var password = AppPassword;
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Registration email requires AccountEmail:From and AppPassword.");
            return false;
        }

        try
        {
            using var message = Compose(from, recipient, reset ? "TEAMLY | استعادة كلمة المرور" : "TEAMLY | تأكيد البريد الإلكتروني",
                CodeHtml(displayName, code, reset));
            await DeliverAsync(message, from, password, CancellationToken.None);
            return true;
        }
        catch (Exception ex) when (ex is MailKit.Net.Smtp.SmtpCommandException or MailKit.Security.AuthenticationException or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException or IOException or SmtpException or FormatException or OperationCanceledException or InvalidOperationException)
        {
            logger.LogWarning(ex, "TEAMLY could not send the {Purpose} code.", reset ? "password reset" : "registration");
            return false;
        }
    }

    private static string CodeHtml(string displayName, string code, bool reset) => EmailLayout.Page(true,
        reset ? "استعادة الحساب" : "تأكيد الحساب", reset ? "استعادة كلمة المرور" : "أهلًا بك في TEAMLY", $"""
        <p style="margin:0"><strong>أهلًا <bdi>{EmailLayout.E(displayName)}</bdi>،</strong></p>
        <p style="margin:4px 0 20px">{(reset ? "أدخل هذا الرمز في نافذة استعادة كلمة المرور، ثم اختر كلمة مرور جديدة." : "أدخل هذا الكود في نافذة تأكيد الحساب لتكمل تسجيل دخولك.")}</p>
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="#eaf4e9" style="border:1px dashed #8fb08f;border-radius:14px">
        <tr><td align="center" dir="ltr" style="padding:18px 8px 6px;color:#1f4a30;font:bold 40px/1.3 Consolas,monospace;letter-spacing:7px">{EmailLayout.E(code)}</td></tr>
        <tr><td align="center" style="padding:0 8px 16px;color:#55695a;font-size:13px">صالح لمدة ١٠ دقائق · يُستخدم مرة واحدة</td></tr></table>
        <p style="margin:20px 0 0;color:#55695a;font-size:14px"><strong style="color:#2f5636">لم تطلب الكود؟</strong> تجاهل الرسالة ولا تشارك الكود مع أحد.</p>
        """);

    public Task<(bool Sent, string? Error)> SendDirectTaskAsync(
        CompanyEmployee employee, DirectEmployeeTaskDto task, string replyUrl, CancellationToken cancellationToken) =>
        SendCompanyMessageAsync(employee.CompanyProviderProfileId, employee.Email, "تكليف بمشروع: " + task.Project.Trim(), (name, email) =>
            EmailLayout.Page(true, "تكليف بمشروع", task.Project.Trim(), $"""
                <p style="margin:0">أهلًا <bdi>{EmailLayout.E(employee.Name)}</bdi>،</p>
                <p style="margin:4px 0 0">اختارتك شركة <strong><bdi>{EmailLayout.E(name)}</bdi></strong> للمشاركة في هذا المشروع.</p>
                """ + EmailLayout.Panel("دورك في المشروع", task.Role)
                + (string.IsNullOrWhiteSpace(task.Note) ? "" : EmailLayout.Panel("تعليمات من الشركة", task.Note.Trim()))
                + """<p style="margin:20px 0 0">حدّد إذا كنت متاحًا للمهمة. بإمكانك إضافة ملاحظة مع ردّك.</p>"""
                + EmailLayout.Button(replyUrl, "ردّ على المهمة"), Contact(true, name, email)), cancellationToken);

    /// <summary>Sends for a company. <paramref name="content"/> is ready HTML; its values must already be encoded.</summary>
    public Task<(bool Sent, string? Error)> SendCompanyAsync(
        int companyProviderProfileId, string recipient, string subject, string title, string content,
        CancellationToken cancellationToken = default) =>
        SendCompanyMessageAsync(companyProviderProfileId, recipient, subject,
            (name, email) => EmailLayout.Page(false, name, title, content, Contact(false, name, email)), cancellationToken);

    private static string Contact(bool arabic, string company, string email) =>
        $"""{(arabic ? "للتواصل مع" : "Contact")} <bdi>{EmailLayout.E(company)}</bdi><br><a dir="ltr" href="mailto:{EmailLayout.E(email)}" style="color:#355e3b">{EmailLayout.E(email)}</a>""";

    private async Task<(bool Sent, string? Error)> SendCompanyMessageAsync(
        int companyProviderProfileId, string recipient, string subject, Func<string, string, string> render,
        CancellationToken cancellationToken)
    {
        var company = await db.ProviderProfiles.AsNoTracking()
            .Include(x => x.User)
            .SingleOrDefaultAsync(x => x.Id == companyProviderProfileId && x.ProviderType == "Company", cancellationToken);
        if (company is null || string.IsNullOrWhiteSpace(company.User.Email))
            return (false, "The registered company email could not be found.");
        var from = SenderAddress;
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(AppPassword))
            return (false, "TEAMLY email delivery is not configured. Contact the administrator.");

        try
        {
            var name = company.DisplayBusinessName;
            var email = company.User.Email;
            using var message = Compose(from, recipient, subject, render(name, email));
            message.ReplyToList.Add(new MailAddress(email));
            await DeliverAsync(message, from, AppPassword!, cancellationToken);
            return (true, null);
        }
        catch (Exception exception) when (exception is MailKit.Net.Smtp.SmtpCommandException or MailKit.Security.AuthenticationException or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException or IOException or SmtpException or FormatException or InvalidOperationException or OperationCanceledException)
        {
            logger.LogWarning(exception, "TEAMLY email delivery failed for company {CompanyProfileId}", companyProviderProfileId);
            return (false, "TEAMLY could not send the email. Retry delivery or contact the administrator.");
        }
    }
}

using MailKit;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Models;
using System.Net;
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
        using var smtp = new MailKit.Net.Smtp.SmtpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await smtp.ConnectAsync("smtp.gmail.com", 465, MailKit.Security.SecureSocketOptions.SslOnConnect, timeout.Token);
        await smtp.AuthenticateAsync(from, password, timeout.Token);
        await smtp.SendAsync(mime, timeout.Token);
        logger.LogInformation("Gmail accepted TEAMLY message {MessageId}.", mime.MessageId);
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
            using var message = new MailMessage
            {
                From = new MailAddress(SenderAddress, "TEAMLY"), Subject = "TEAMLY · " + notice.Title,
                IsBodyHtml = true, Body = $"""
                    <div dir="{(decision ? "rtl" : "auto")}" style="font:16px/1.8 Tahoma,Arial;color:#253c2d;background:#f2f7ef;padding:30px">
                    <h2 style="color:#355e3b">TEAMLY</h2><h3>{WebUtility.HtmlEncode(notice.Title)}</h3>
                    <p dir="auto">{WebUtility.HtmlEncode(notice.Body).Replace("\n", "<br>")}</p>
                    <a style="color:#355e3b" href="{WebUtility.HtmlEncode(url)}">{action}</a></div>
                    """
            };
            message.To.Add(notice.User.Email);
            await DeliverAsync(message, SenderAddress, AppPassword, ct);
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Email delivery failed for notice {Id}", notice.Id);
            return false;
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
            using var message = new MailMessage(from, recipient)
            {
                Subject = reset ? "TEAMLY | استعادة كلمة المرور" : "TEAMLY | تأكيد البريد الإلكتروني",
                BodyEncoding = System.Text.Encoding.UTF8,
                SubjectEncoding = System.Text.Encoding.UTF8,
                Body = reset ? $"رمز استعادة كلمة المرور هو {code}. صالح لمدة ١٠ دقائق." : $"أهلًا {displayName}، كود تأكيد حساب TEAMLY هو {code}. صالح لمدة ١٠ دقائق ويُستخدم مرة واحدة."
            };
            var logoId = $"{Guid.NewGuid():N}@teamly";
            var html = AlternateView.CreateAlternateViewFromString(
                ConfirmationHtml(displayName, code, logoId, reset), System.Text.Encoding.UTF8, "text/html");
            message.AlternateViews.Add(html);
            var logo = new LinkedResource(Path.Combine(environment.WebRootPath, "img", "logo3.png"), "image/png")
            {
                ContentId = logoId,
                TransferEncoding = System.Net.Mime.TransferEncoding.Base64
            };
            html.LinkedResources.Add(logo);
            await DeliverAsync(message, from, password, CancellationToken.None);
            return true;
        }
        catch (Exception ex) when (ex is MailKit.Net.Smtp.SmtpCommandException or MailKit.Security.AuthenticationException or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException or IOException or SmtpException or FormatException or OperationCanceledException or InvalidOperationException)
        {
            logger.LogWarning(ex, "TEAMLY could not send the {Purpose} code.", reset ? "password reset" : "registration");
            return false;
        }
    }

    private static string ConfirmationHtml(string displayName, string code, string logoId, bool reset) => $"""
        <!doctype html>
        <html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"></head>
        <body style="margin:0;background:#edf2eb;color:#203e31;font-family:Tahoma,Arial,sans-serif">
        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" bgcolor="#edf2eb"><tr><td align="center" style="padding:24px 12px">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" bgcolor="#fffef9" style="max-width:540px;border:1px solid #cfdcd0;border-radius:20px;overflow:hidden">
            <tr><td bgcolor="#193e32" style="border-radius:19px 19px 0 0;padding:20px 24px 24px;background-image:repeating-radial-gradient(circle at 0% 115%,transparent 0,transparent 16px,#365849 17px,transparent 18px,transparent 33px),linear-gradient(110deg,#a8c9a5 0%,#365e49 40%,#193e32 78%)">
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0"><tr>
                <td align="right" valign="top" style="color:#c6dfbf;font:700 13px/1.6 Tahoma,Arial,sans-serif">{(reset ? "استعادة الحساب" : "تأكيد الحساب")}</td>
                <td align="left" width="96">
                  <img src="cid:{logoId}" width="96" height="52" alt="TEAMLY" style="display:block;border:0;color:#355e3b">
                </td>
              </tr></table>
              <h1 style="margin:22px 0 0;color:#fffef9;font-size:29px;line-height:1.55;text-align:right">{(reset ? "استعادة كلمة مرور" : "تذكرة دخولك إلى")} <bdi dir="ltr">TEAMLY</bdi></h1>
            </td></tr>
            <tr><td align="right" style="padding:22px 24px 0">
              <p style="margin:0;font-size:17px;font-weight:bold;line-height:1.7">أهلًا {WebUtility.HtmlEncode(displayName)}،</p>
              <p style="margin:5px 0 18px;color:#4a6055;font-size:15px;line-height:1.8">{(reset ? "أدخل هذا الرمز في نافذة استعادة كلمة المرور، ثم اختر كلمة مرور جديدة." : "أدخل الكود التالي في نافذة تأكيد الحساب لتكمل تسجيل دخولك.")}</p>
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" bgcolor="#dfecda" style="border:1px solid #b7cfb7;border-radius:14px">
                <tr><td align="center" style="padding:16px 8px 2px;color:#466849;font-size:13px">كود التأكيد</td></tr>
                <tr><td align="center" dir="ltr" style="padding:0 6px 14px;color:#204b36;font:bold 40px/1.35 Consolas,monospace;letter-spacing:5px">{WebUtility.HtmlEncode(code)}</td></tr>
                <tr><td style="border-top:2px dashed #acc6ac;padding:10px 14px">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="color:#37553f;font-size:12px"><tr>
                    <td align="right">صالح لمدة <strong>١٠ دقائق</strong></td><td align="left">استخدام واحد</td>
                  </tr></table>
                </td></tr>
              </table>
              <p style="margin:20px 0 24px;padding-right:12px;border-right:3px solid #c39854;color:#566559;font-size:13px;line-height:1.8"><strong style="color:#354d3d">لم تطلب الكود؟</strong><br>تجاهل الرسالة ولا تشارك الكود مع أحد.</p>
            </td></tr>
          </table>
        </td></tr></table></body></html>
        """;

    public Task<(bool Sent, string? Error)> SendDirectTaskAsync(
        CompanyEmployee employee, DirectEmployeeTaskDto task, string replyUrl, CancellationToken cancellationToken)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        var subject = "تكليف بمشروع: " + task.Project.Trim().Replace('\r', ' ').Replace('\n', ' ');
        var note = string.IsNullOrWhiteSpace(task.Note) ? "" : $"""
            <div style="margin:16px 0 0;padding:4px 14px;border-right:3px solid #a8c9a5">
              <strong style="color:#49654f;font-size:13px">تعليمات من الشركة</strong>
              <p dir="auto" style="margin:4px 0 0">{E(task.Note.Trim()).ReplaceLineEndings("<br>")}</p>
            </div>
            """;
        var logoId = $"{Guid.NewGuid():N}@teamly";
        return SendCompanyMessageAsync(employee.CompanyProviderProfileId, employee.Email, subject, (name, email) => $"""
            <!doctype html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body style="margin:0">
            <table role="presentation" dir="rtl" width="100%" cellpadding="0" cellspacing="0" bgcolor="#edf3ec" style="font:15px/1.8 Tahoma,Arial,sans-serif;color:#243d2e">
            <tr><td align="center" style="padding:24px 10px">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="#ffffff" style="max-width:540px;border:1px solid #d4e2d4;border-radius:18px">
              <tr><td bgcolor="#deebd9" align="right" style="padding:18px 24px;border-radius:17px 17px 0 0">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr>
                  <td align="right" style="color:#355e3b;font-weight:bold">تكليف بمشروع</td>
                  <td align="left"><img src="cid:{logoId}" width="80" alt="TEAMLY" style="display:block;border:0"></td>
                </tr></table>
                <h1 dir="auto" style="margin:12px 0 0;font-size:27px;line-height:1.45;color:#203f30;overflow-wrap:anywhere">{E(task.Project)}</h1>
              </td></tr>
              <tr><td align="right" style="padding:22px 24px;overflow-wrap:anywhere">
                <p style="margin:0">أهلًا <bdi>{E(employee.Name)}</bdi>،</p>
                <p style="margin:4px 0 16px">اختارتك شركة <strong><bdi>{E(name)}</bdi></strong> للمشاركة في هذا المشروع.</p>
                <div style="background:#f3f7f0;border:1px solid #dae5d7;border-radius:10px;padding:10px 16px">
                  <span style="font-size:13px;color:#536c58">دورك في المشروع</span><br>
                  <strong dir="auto" style="font-size:18px">{E(task.Role)}</strong>
                </div>
                {note}
                <p style="margin:20px 0 10px">حدّد إذا كنت متاحًا للمهمة. بإمكانك إضافة ملاحظة مع ردّك.</p>
                <a href="{E(replyUrl)}" style="display:inline-block;background:#355e3b;border-radius:9px;padding:10px 26px;color:#ffffff;font-weight:bold;text-decoration:none">ردّ على المهمة</a>
              </td></tr>
              <tr><td align="right" style="border-top:1px solid #e2eae1;padding:14px 24px;color:#526457;font-size:13px">
                للتواصل مع الشركة عبر البريد<br><a dir="ltr" href="mailto:{E(email)}" style="display:inline-block;color:#355e3b">{E(email)}</a>
              </td></tr></table>
            </td></tr></table></body></html>
            """, logoId, cancellationToken);
    }

    public Task<(bool Sent, string? Error)> SendCompanyAsync(
        int companyProviderProfileId, string recipient, string subject, string htmlBody,
        CancellationToken cancellationToken = default) =>
        SendCompanyMessageAsync(companyProviderProfileId, recipient, subject, (name, email) =>
            $"<p><strong>Company:</strong> {WebUtility.HtmlEncode(name)}<br><strong>Company email:</strong> {WebUtility.HtmlEncode(email)}</p>" + htmlBody,
            null, cancellationToken);

    private async Task<(bool Sent, string? Error)> SendCompanyMessageAsync(
        int companyProviderProfileId, string recipient, string subject, Func<string, string, string> render,
        string? logoId, CancellationToken cancellationToken)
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
            using var message = new MailMessage
            {
                From = new MailAddress(from, "TEAMLY"),
                Subject = subject,
                IsBodyHtml = true,
                Body = render(name, email),
                BodyEncoding = System.Text.Encoding.UTF8
            };
            if (logoId != null)
            {
                var html = AlternateView.CreateAlternateViewFromString(message.Body, System.Text.Encoding.UTF8, "text/html");
                message.AlternateViews.Add(html);
                html.LinkedResources.Add(new LinkedResource(Path.Combine(environment.WebRootPath, "img", "logo3.png"), "image/png")
                {
                    ContentId = logoId,
                    TransferEncoding = System.Net.Mime.TransferEncoding.Base64
                });
                message.Body = "";
            }
            message.To.Add(new MailAddress(recipient));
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

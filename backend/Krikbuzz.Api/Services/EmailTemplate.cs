using System.Net;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Services;

public static class EmailTemplate
{
    public static string Subject(string purpose) =>
        purpose switch
        {
            EmailOtpPurposes.VerifyEmail => "Verify your Krikbuzz Live email",
            EmailOtpPurposes.ChangeEmail => "Confirm your new Krikbuzz Live email",
            EmailOtpPurposes.ResetPassword => "Reset your Krikbuzz Live password",
            _ => "Your Krikbuzz Live security code"
        };

    public static string Intro(string purpose) =>
        purpose switch
        {
            EmailOtpPurposes.VerifyEmail => "Verify your email to unlock a trusted Krikbuzz fan profile.",
            EmailOtpPurposes.ChangeEmail => "Confirm this address to update your Krikbuzz Live email.",
            EmailOtpPurposes.ResetPassword => "Use this code to securely reset your Krikbuzz Live password.",
            _ => "Use this one-time security code to continue."
        };

    public static string PlainText(string purpose, string code) =>
        $"""
        Krikbuzz Live

        {Intro(purpose)}

        Your six-digit code: {code}

        This code expires in 10 minutes. Never share it with anyone. Krikbuzz Live staff will never ask for it.

        If you did not request this, you can safely ignore this email.
        """;

    public static string Html(string purpose, string code)
    {
        var subject = WebUtility.HtmlEncode(Subject(purpose));
        var intro = WebUtility.HtmlEncode(Intro(purpose));
        var safeCode = WebUtility.HtmlEncode(code);
        return $$"""
        <!doctype html>
        <html lang="en">
          <body style="margin:0;padding:0;background:#f3f7ef;font-family:Arial,Helvetica,sans-serif;color:#203326;">
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background:#f3f7ef;padding:28px 12px;">
              <tr>
                <td align="center">
                  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:560px;background:#ffffff;border:1px solid #dfe8da;border-radius:22px;overflow:hidden;box-shadow:0 14px 38px rgba(27,55,34,.10);">
                    <tr>
                      <td style="padding:28px 30px 18px;background:linear-gradient(135deg,#10271d,#1e4a2c);">
                        <span style="display:inline-block;padding:8px 11px;border-radius:10px;background:#d7f45b;color:#18301d;font-size:20px;font-weight:900;line-height:1;">K</span>
                        <span style="display:inline-block;margin-left:9px;color:#ffffff;font-size:20px;font-weight:800;letter-spacing:-.4px;">krikbuzz<span style="color:#ccea74;">live</span></span>
                      </td>
                    </tr>
                    <tr>
                      <td style="padding:30px;">
                        <p style="margin:0 0 8px;color:#5e7863;font-size:11px;font-weight:800;letter-spacing:1.4px;text-transform:uppercase;">Secure account action</p>
                        <h1 style="margin:0 0 12px;color:#1f3526;font-size:25px;line-height:1.25;">{{subject}}</h1>
                        <p style="margin:0 0 24px;color:#637168;font-size:15px;line-height:1.6;">{{intro}}</p>
                        <div style="padding:22px 16px;border:1px solid #dce8d4;border-radius:16px;background:#f7faf4;text-align:center;">
                          <p style="margin:0 0 8px;color:#6e7e70;font-size:11px;font-weight:800;letter-spacing:1.2px;text-transform:uppercase;">Your six-digit code</p>
                          <p style="margin:0;color:#214d2d;font-size:34px;font-weight:900;letter-spacing:8px;line-height:1.2;">{{safeCode}}</p>
                        </div>
                        <p style="margin:22px 0 0;color:#66756b;font-size:13px;line-height:1.6;">This code expires in <strong>10 minutes</strong>. Never share it with anyone. Krikbuzz Live staff will never ask for your code.</p>
                        <p style="margin:14px 0 0;color:#8a958c;font-size:12px;line-height:1.6;">If you did not request this action, you can safely ignore this email.</p>
                      </td>
                    </tr>
                    <tr>
                      <td style="padding:18px 30px;border-top:1px solid #e9eee6;background:#fbfcfa;color:#8a958c;font-size:11px;">
                        Krikbuzz Live · Live cricket, grounded in every ball
                      </td>
                    </tr>
                  </table>
                </td>
              </tr>
            </table>
          </body>
        </html>
        """;
    }
}

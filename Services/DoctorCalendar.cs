using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HospitalIS.Data;
using HospitalIS.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HospitalIS.Services;

// A Google service account needs write access to each radiologist's test calendar.
// The private key is read locally. Only the visit number and its 30-minute slot leave the app.
public class DoctorCalendar(HttpClient http, IConfiguration config, IWebHostEnvironment env, IMemoryCache cache)
{
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private const string CalendarApi = "https://www.googleapis.com/calendar/v3/calendars/";
    private string KeyPath => Path.GetFullPath(config["Calendar:CredentialsFile"] ??
        "App_Data/google-service-account.json", env.ContentRootPath);
    public bool IsConfigured(Doctor doctor) => !string.IsNullOrWhiteSpace(doctor.CalendarId) && File.Exists(KeyPath);

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        var key = "google-token:" + KeyPath;
        if (cache.TryGetValue(key, out string? token) && token != null) return token;
        using var credentials = JsonDocument.Parse(await File.ReadAllTextAsync(KeyPath, ct));
        var json = credentials.RootElement;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        static string Encode(object data) => WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(data));
        var header = Encode(new { alg = "RS256", typ = "JWT" });
        var claims = Encode(new { iss = json.GetProperty("client_email").GetString(),
            scope = "https://www.googleapis.com/auth/calendar.events", aud = TokenUrl, iat = now, exp = now + 3600 });
        using var rsa = RSA.Create();
        rsa.ImportFromPem(json.GetProperty("private_key").GetString()!);
        var input = header + "." + claims;
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var payload = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = input + "." + WebEncoders.Base64UrlEncode(signature)
        });
        using var response = await http.PostAsync(TokenUrl, payload, ct);
        response.EnsureSuccessStatusCode();
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        token = result.RootElement.GetProperty("access_token").GetString() ?? throw new JsonException();
        cache.Set(key, token, TimeSpan.FromMinutes(50));
        return token;
    }

    public async Task WriteAsync(Appointment visit, CancellationToken ct)
    {
        if (!IsConfigured(visit.Doctor)) throw new InvalidOperationException("Calendar setup required.");
        var token = await TokenAsync(ct);
        var collection = CalendarApi + Uri.EscapeDataString(visit.Doctor.CalendarId!) + "/events";
        var resource = collection + "/" + Uri.EscapeDataString(visit.GoogleEventId);
        async Task<HttpStatusCode> Send(HttpMethod method)
        {
            var url = method == HttpMethod.Post ? collection : resource;
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (method != HttpMethod.Delete)
            {
                request.Content = JsonContent.Create(new
                {
                    id = visit.GoogleEventId,
                    summary = $"Radiology visit #{visit.AppointmentId}",
                    start = new { dateTime = visit.StartsAt.ToUniversalTime() },
                    end = new { dateTime = visit.StartsAt.AddMinutes(Clinic.ExamMinutes).ToUniversalTime() }
                });
            }
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized) cache.Remove("google-token:" + KeyPath);
            return response.StatusCode;
        }
        HttpStatusCode result;
        if (visit.Status == VisitStatus.Cancelled)
        {
            result = await Send(HttpMethod.Delete);
            if (result is HttpStatusCode.NotFound or HttpStatusCode.Gone) return;
        }
        else
        {
            result = visit.CalendarPublished ? await Send(HttpMethod.Put) : HttpStatusCode.NotFound;
            if (result == HttpStatusCode.NotFound)
            {
                result = await Send(HttpMethod.Post);
                // A previous insert may have reached Google even if the response was lost.
                if (result == HttpStatusCode.Conflict) result = await Send(HttpMethod.Put);
            }
        }
        if ((int)result is < 200 or >= 300) throw new HttpRequestException($"Calendar returned {(int)result}.");
    }
}

public class CalendarSync(AppDbContext db, DoctorCalendar calendar, ILogger<CalendarSync> log)
{
    public async Task<bool> SendAsync(int id, CancellationToken ct = default)
    {
        // Serialize retries with appointment changes, even across multiple app instances.
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var visit = await db.Appointments.FromSqlInterpolated(
            $"SELECT * FROM appointments WHERE appointment_id = {id} FOR UPDATE").SingleAsync(ct);
        if (!visit.CalendarPending) return true;
        await db.Entry(visit).Reference(a => a.Doctor).LoadAsync(ct);
        if (!calendar.IsConfigured(visit.Doctor)) return false;
        try { await calendar.WriteAsync(visit, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or
            JsonException or CryptographicException or InvalidOperationException or ArgumentException or
            KeyNotFoundException or UnauthorizedAccessException)
        {
            log.LogWarning("Calendar sync pending for visit {Id}: {Reason}", id, ex.GetType().Name);
            return false;
        }
        visit.CalendarPending = false;
        visit.CalendarPublished = visit.Status != VisitStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}

public class CalendarRetry(IServiceScopeFactory scopes, ILogger<CalendarRetry> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var sync = scope.ServiceProvider.GetRequiredService<CalendarSync>();
                var ids = await db.Appointments.Where(a => a.CalendarPending && a.Doctor.CalendarId != null)
                    .OrderBy(a => a.AppointmentId).Select(a => a.AppointmentId).ToListAsync(ct);
                foreach (var id in ids) await sync.SendAsync(id, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "Calendar retry will resume next minute.");
            }
        }
    }
}

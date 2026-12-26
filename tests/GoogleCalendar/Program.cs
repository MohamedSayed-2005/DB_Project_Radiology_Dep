using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HospitalIS.Models;
using HospitalIS.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

// No live client, external requests, persistent keys or real calendar are used.
var builder = WebApplication.CreateBuilder();
var keyFile = Path.GetTempFileName();
try
{
    using var rsa = RSA.Create(2048);
    await File.WriteAllTextAsync(keyFile, JsonSerializer.Serialize(new
        { client_email = "calendar@test.invalid", private_key = rsa.ExportPkcs8PrivateKeyPem() }));
    builder.Configuration["Calendar:CredentialsFile"] = keyFile;
    using var cache = new MemoryCache(new MemoryCacheOptions());
    var handler = new RecordingHandler(rsa);
    using var http = new HttpClient(handler);
    var calendar = new DoctorCalendar(http, builder.Configuration, builder.Environment, cache);
    var visit = new Appointment { Doctor = new Doctor { CalendarId = "doctor@test.invalid" },
        StartsAt = DateTime.UtcNow.AddHours(1), AppointmentId = 123, Request = "private",
        Patient = new Patient { FullName = "private" } };
    await calendar.WriteAsync(visit, default);
    visit.CalendarPublished = true;
    visit.StartsAt = visit.StartsAt.AddDays(1);
    await calendar.WriteAsync(visit, default);
    visit.Status = VisitStatus.Cancelled;
    await calendar.WriteAsync(visit, default);
    await calendar.WriteAsync(visit, default); // Already removed.
    if (handler.Methods != "POST PUT DELETE DELETE " || handler.Uid != visit.GoogleEventId ||
        handler.Start != visit.StartsAt || handler.Tokens != 1) throw new Exception("Unexpected calendar sequence.");
    Console.WriteLine("PASS OAuth signature and scope, create, stable-ID update, delete, repeat delete, no clinical details.");
}
finally { File.Delete(keyFile); }

sealed class RecordingHandler(RSA key) : HttpMessageHandler
{
    public int Tokens;
    public string Methods = "";
    public string? Uid;
    public DateTime Start;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var url = request.RequestUri!;
        if (url.AbsoluteUri == "https://oauth2.googleapis.com/token")
        {
            var fields = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
            var parts = fields["assertion"].ToString().Split('.');
            if (!key.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), WebEncoders.Base64UrlDecode(parts[2]),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw new Exception("Invalid JWT");
            using var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(parts[1]));
            if (claims.RootElement.GetProperty("scope").GetString() != "https://www.googleapis.com/auth/calendar.events")
                throw new Exception("Unexpected scope");
            Tokens++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"access_token\":\"test-token\"}") };
        }
        var path = "https://www.googleapis.com/calendar/v3/calendars/doctor@test.invalid/events";
        if (request.Method != HttpMethod.Post) path += "/" + Uid;
        if (Uri.UnescapeDataString(url.AbsoluteUri) != path || request.Headers.Authorization?.ToString() != "Bearer test-token")
            throw new Exception("Wrong calendar, event or authentication");
        Methods += request.Method.Method + " ";
        if (request.Method == HttpMethod.Delete)
            return new HttpResponseMessage(Methods.EndsWith("DELETE DELETE ") ? HttpStatusCode.Gone : HttpStatusCode.NoContent);
        var payload = await request.Content!.ReadAsStringAsync(ct);
        using var body = JsonDocument.Parse(payload);
        var json = body.RootElement;
        var eventId = json.GetProperty("id").GetString();
        if (payload.Contains("private") || eventId == null || (Uid != null && eventId != Uid)) throw new Exception("Bad event");
        Uid = eventId;
        Start = json.GetProperty("start").GetProperty("dateTime").GetDateTime();
        if (json.GetProperty("end").GetProperty("dateTime").GetDateTime() != Start.AddMinutes(30))
            throw new Exception("Bad slot duration");
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

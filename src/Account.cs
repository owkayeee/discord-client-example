using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.Json;

public static class Account {
    public const string url = "https://discord.com/api/v9/";
    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " + "discord/1.0.9269 Chrome/152.0.7977.169 Electron/44.10.2 Safari/537.36";

    // build an httpclient pointed at the discord api
    public static HttpClient CreateClient(string token) {

        var http = new HttpClient {
            BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(20)
        };

        // signed in, send the token otherwise the header stays empty
        if (token.Length > 0)
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(token);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return http;
    }

    public static async Task<string> SignInAsync() {
        var (key, ticket) = await Auth.SignInAsync();

        using var http = CreateClient(string.Empty);
        return await UnwrapTokenAsync(http, ticket, key);
    }

    // exechanges the ticket with a real token
    public static async Task<string> UnwrapTokenAsync(HttpClient http, string ticket, RSA key) {

        using var answer = await http.PostAsync("users/@me/remote-auth/login",
            new StringContent(JsonSerializer.Serialize(new {ticket}), Encoding.UTF8, "application/json"));
        
        var body = await answer.Content.ReadAsStringAsync();
        if (!answer.IsSuccessStatusCode) {
            // You can directly set the token variable to your real discord token to bypass the captcha
            if (body.Contains("captcha-required")) {
                throw new InvalidOperationException($"A captcha is required please wait a few hours and retry : {(int)answer.StatusCode}): {body}");
            }
            else {
                throw new InvalidOperationException($"remote-auth refused ({(int)answer.StatusCode}): {body}");
            }
        }

        if (!body.StartsWith('{')) throw new InvalidOperationException(body);

        using var login = JsonDocument.Parse(body);
        
        var encrypted = Convert.FromBase64String(login.RootElement.GetProperty("encrypted_token").GetString()!);
        return Encoding.UTF8.GetString(key.Decrypt(encrypted, RSAEncryptionPadding.OaepSHA256)); // only our private key can read it
    }

    public static async Task<JsonObject> GetUserDataAsync(string token) {
        using var http = CreateClient(token);

        // more data on: https://docs.discord.food/
        var UserData = new JsonObject {
            ["me"] = JsonNode.Parse(await http.GetStringAsync("users/@me")),
            ["guilds"] = JsonNode.Parse(await http.GetStringAsync("users/@me/guilds")),
            ["relationships"] = JsonNode.Parse(await http.GetStringAsync("users/@me/relationships")),
            ["channels"] = JsonNode.Parse(await http.GetStringAsync("users/@me/channels")),
        };

        return UserData;
    }
}

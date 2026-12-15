using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net.WebSockets;
using QRCoder;

public static class Auth {
    const string url = "wss://remote-auth-gateway.discord.gg/?v=2"; // socket used for the qrcode login

    static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // every frame is a json object sent as text
    static async Task Send(ClientWebSocket c, object o) =>
        await c.SendAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(o)), WebSocketMessageType.Text, true, default);
        
    public static async Task<(RSA Key, string Ticket)> SignInAsync() {
        var key = RSA.Create(2048);

        var publicDer = key.ExportSubjectPublicKeyInfo();

        string? fingerPrint = null;
        string? qurl = null;
        var ticket = string.Empty;

        static async Task<ClientWebSocket> OpenSocketAsync() {
            var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader("Origin","https://discord.com");
            // this is the headers discord check for
            socket.Options.SetRequestHeader("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) discord/1.0.9269 Chrome/152.0.7977.169 Electron/44.10.2 Safari/537.36");
            await socket.ConnectAsync(new Uri(url), default);
            return socket;
        }

        var socket = await OpenSocketAsync();

        var frame = new byte[64 * 1024];

        try {
            while (ticket.Length == 0) {
                var read = await socket.ReceiveAsync(frame, default);
                // the qr code timed out
                if (read.MessageType == WebSocketMessageType.Close)
                    throw new IOException($"the qrcode socket closed: {socket.CloseStatus} "
                        + (socket.CloseStatus == (WebSocketCloseStatus)4003
                        ? "qrcode expired pls try again" : socket.CloseStatusDescription));

                using var doc = JsonDocument.Parse(frame.AsMemory(0, read.Count));
                var root = doc.RootElement;
                var op = root.GetProperty("op").GetString(); // the event name
                switch (op) {
                    // send our public key to prove who we are
                    case "hello":
                        await Send(socket, new { op = "init", encoded_public_key = Convert.ToBase64String(publicDer) });
                        break;

                    // discord sends a secret encrypted with our public key only we can read it so we own the key
                    case "nonce_proof":
                        var nonce = key.Decrypt(Convert.FromBase64String(root.GetProperty("encrypted_nonce").GetString()!),
                            RSAEncryptionPadding.OaepSHA256);
                        await Send(socket, new { op = "nonce_proof", nonce = B64Url(nonce) });
                        break;

                     // the qr code is ready
                    case "pending_remote_init":
                        fingerPrint = root.GetProperty("fingerprint").GetString();
                        break;

                    // scanned the qr code
                    case "pending_ticket":
                        break;

                    // login confirmed on the phone
                    case "pending_login":
                        ticket = root.GetProperty("ticket").GetString()!;
                        break;

                    // user declined the login
                    case "cancel":
                        throw new OperationCanceledException("Canceled");
                }


                if (fingerPrint is not null && qurl is null) {
                    qurl = $"https://discord.com/ra/{fingerPrint}";
                    System.Console.WriteLine(qurl);

                    using var qrcode = new QRCodeGenerator();
                    // print the qrcode
                    System.Console.WriteLine(new AsciiQRCode(qrcode.CreateQrCode(qurl, QRCodeGenerator.ECCLevel.L)).GetGraphicSmall());
                }
            }
        }
        finally {
            // always close the socket
            socket.Dispose();
        }

        return (key, ticket);
    }
}
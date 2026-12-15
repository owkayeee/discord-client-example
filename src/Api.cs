using System.Text.Json.Nodes;

public static class Api {
    // delete every message the user sent in a channel
    public static async Task DeleteMessagesAsync(string token, string channelId) {
        using var http = Account.CreateClient(token);

        var me = JsonNode.Parse(await http.GetStringAsync("users/@me"));
        var myId = me?["id"]?.GetValue<string>();

        string? before = null; // discord answers newest first
        var count = 0;

        while (true) {
            // first page then pages going backward from the oldest message seen
            var url = before is null ? $"channels/{channelId}/messages?limit=100" : $"channels/{channelId}/messages?limit=100&before={before}";

            // requestException if the channel id is wrong (or private)
            var batch = JsonNode.Parse(await http.GetStringAsync(url))!.AsArray();
            if (batch.Count == 0) break; // channel fully read


            foreach (var message in batch) {
                // if the message is not from userid continue
                var authorId = message?["author"]?["id"]?.GetValue<string>();
                if (authorId != myId) continue;

                var messageId = message!["id"]!.GetValue<string>();
                var messageContent = message!["content"]?.GetValue<string>();
                using var answer = await http.DeleteAsync($"channels/{channelId}/messages/{messageId}");

                if (answer.IsSuccessStatusCode) {
                    count++;
                    System.Console.WriteLine($"content:{messageContent} id:{messageId} number:{count}");
                }
                else Console.WriteLine($"error {messageId} : {answer.StatusCode}");

                await Task.Delay(1200);
            }

            // oldest id of this batch where the next page starts
            before = batch[^1]?["id"]?.GetValue<string>();
        }

        Console.WriteLine($"{count} Messages deleted !");
    }
}

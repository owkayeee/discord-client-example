await StartAsync();

static async Task StartAsync() {
    var token = await Account.SignInAsync();
    var userData = await Account.GetUserDataAsync(token);

    var username = userData["me"]?["username"]?.GetValue<string>();
    var globalname = userData["me"]?["global_name"]?.GetValue<string>();

    System.Console.WriteLine($"Hello {globalname} ({username})!");
    await DeleteMessage(token);
}

static async Task DeleteMessage(string token) {
    System.Console.WriteLine("Enter the channel id where you want to delete messages: ");
    var channelId = System.Console.ReadLine();

    await Api.DeleteMessagesAsync(token, channelId ?? string.Empty);
}

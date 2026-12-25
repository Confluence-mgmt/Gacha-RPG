using Game.Server.Hosting;

var app = ServerApp.Build(args);
ServerApp.Migrate(app);
await app.RunAsync();

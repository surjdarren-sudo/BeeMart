var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var defaultFilesOptions = new DefaultFilesOptions();
defaultFilesOptions.DefaultFileNames.Clear();
defaultFilesOptions.DefaultFileNames.Add("login.html");

app.UseDefaultFiles(defaultFilesOptions);
app.UseStaticFiles();

app.Run();
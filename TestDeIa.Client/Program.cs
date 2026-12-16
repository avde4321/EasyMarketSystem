using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using TestDeIa.Client;
using TestDeIa.Client.Configuration;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddClientComposition(
    builder.Configuration,
    builder.HostEnvironment.BaseAddress,
    builder.HostEnvironment.Environment == "Development");

await builder.Build().RunAsync();


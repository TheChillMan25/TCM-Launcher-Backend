using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TCM_Launcher_Backend;
using TCM_Launcher_Backend.Interfaces;
using TCM_Launcher_Backend.Services;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using Google.Api.Gax;
using Google.Cloud.Storage.V1;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

/// GOOGLE FIREBASE
string firebaseConfig = builder.Configuration["FIREBASE_CONFIG_JSON"];
if (string.IsNullOrEmpty(firebaseConfig) && File.Exists("firebase_config.json"))
{
    firebaseConfig = File.ReadAllText("firebase_config.json");
}

string emulatorHost = builder.Configuration["FIRESTORE_EMULATOR_HOST"];

if (!string.IsNullOrEmpty(emulatorHost))
{
    Environment.SetEnvironmentVariable("FIRESTORE_EMULATOR_HOST", emulatorHost);
}

//NEEDS HTTP
string storageEmulatorHost = builder.Configuration["STORAGE_EMULATOR_HOST"];

if (!string.IsNullOrEmpty(storageEmulatorHost))
{
    Environment.SetEnvironmentVariable("STORAGE_EMULATOR_HOST", storageEmulatorHost);
}

string projectId = builder.Configuration["FIREBASE_PROJECT_ID"] ?? "tcm-launcher";

GoogleCredential? googleCredential = null;

if (!string.IsNullOrEmpty(firebaseConfig))
{
    googleCredential = CredentialFactory.FromJson<ServiceAccountCredential>(firebaseConfig).ToGoogleCredential();
}
else if (File.Exists("firebase_config.json"))
{
    googleCredential = CredentialFactory.FromFile<ServiceAccountCredential>("firebase_config.json").ToGoogleCredential();
}

if (!string.IsNullOrEmpty(firebaseConfig) && FirebaseApp.DefaultInstance == null)
{
    FirebaseApp.Create(new AppOptions
    {
        Credential = googleCredential
    });
}

if(googleCredential != null)
{
    builder.Services.AddSingleton(UrlSigner.FromCredential(googleCredential));
}

builder.Services.AddSingleton(provider =>
{
    var firestoreBuilder = new FirestoreDbBuilder
    {
        ProjectId = projectId,
        EmulatorDetection = EmulatorDetection.EmulatorOrProduction
    };

    if(string.IsNullOrEmpty(emulatorHost) && googleCredential != null)
    {
        firestoreBuilder.Credential = googleCredential;
    }
    return firestoreBuilder.Build();
});

builder.Services.AddSingleton(provider =>
{
    var storageBuilder = new StorageClientBuilder
    {
        EmulatorDetection = EmulatorDetection.EmulatorOrProduction
    };
    if (string.IsNullOrEmpty(storageEmulatorHost) && googleCredential != null)
    {
        storageBuilder.Credential = googleCredential;
    }
    return storageBuilder.Build();
});
///

builder.Services.AddHttpClient<IModSearchService, ModSearchService>();
builder.Services.AddHttpClient<IModDetailsService, ModDetailsService>();
builder.Services.AddHttpClient<IFirebaseService, FirebaseService>();
builder.Services.AddMemoryCache();

builder.Build().Run();

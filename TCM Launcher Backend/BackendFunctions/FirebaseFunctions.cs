using FirebaseAdmin.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Text.Json;
using TCM_Launcher_Backend.Interfaces;
using TCML_Class_library;

namespace TCM_Launcher_Backend.BackendFunctions;

public class FirebaseFunctions
{
    private readonly ILogger<FirebaseFunctions> _logger;
    private readonly IFirebaseService firebaseService;
    private readonly IConfiguration configuration;

    public FirebaseFunctions(ILogger<FirebaseFunctions> logger, IFirebaseService firebaseService, IConfiguration configuration)
    {
        _logger = logger;
        this.firebaseService = firebaseService;
        this.configuration = configuration;
    }

    [Function("GetFirebaseToken")]
    public async Task<IActionResult> GetFirebaseToken([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "auth/firebase-token")] HttpRequest req)
    {
        var validData = await firebaseService.GetOrRegisterUserAsync(req);
        if (validData == null) return new UnauthorizedResult();

        string uuid = validData.Value.Item1.UUID;
        string customToken = await FirebaseAuth.DefaultInstance.CreateCustomTokenAsync(uuid);
        string apiKey = configuration["FIREBASE_API_KEY"];

        return new ObjectResult(new {token = customToken, uuid, apiKey});
    }

    [Function("RefreshToken")]
    public async Task<IActionResult> RefreshToken([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "auth/refresh-token")] HttpRequest req)
    {
        var form = await req.ReadFormAsync();
        string refreshToken = form["refreshToken"];
        if (string.IsNullOrEmpty(refreshToken)) return new BadRequestResult();

        string apiKey = configuration["FIREBASE_API_KEY"];

        string url = $"https://securetoken.googleapis.com/v1/token?key={apiKey}";
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            { "grant_type", "refresh_token" },
            { "refresh_token", refreshToken }
        });
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = content;

        var client = new HttpClient();
        var response = await client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            Console.WriteLine(error);
            return new UnauthorizedResult();
        }

        var stream = await response.Content.ReadAsStreamAsync();
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        return new OkObjectResult(new
        {
            idToken = root.GetProperty("id_token").GetString(),
            refreshToken = root.GetProperty("refresh_token").GetString(),
            expiresIn = root.GetProperty("expires_in").GetString()
        });
    }

    [Function("SearchFriends")]
    public async Task<IActionResult> SearchFriends([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "friends/search")] HttpRequest req)
    {
        var validData = await firebaseService.GetOrRegisterUserAsync(req);
        if (validData == null) return new UnauthorizedResult();

        var list = await firebaseService.SearchUsersAsync(req, validData.Value.Item1);

        return new ObjectResult(list);
    }

    [Function("AddFriendRequest")]
    public async Task<IActionResult> AddFriendRequest([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "friends/add/{targetUuid}")]  HttpRequest req, string targetUuid)
    {
        var fR = await firebaseService.SendFriendRequestAsync(req, targetUuid);
        return new ObjectResult(fR);
    }

    [Function("UpdateFriendRequest")]
    public async Task<IActionResult> UpdateFriendRequest([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "friends/update/{requestId}/{value}")] HttpRequest req, string requestId, string value)
    {
        if (!bool.TryParse(value, out bool parsed)) return new BadRequestResult();
        var success = await firebaseService.UpdateRequestAsync(req, requestId, parsed);
        return success ? new OkResult() : new BadRequestResult();
    }

    [Function("RemoveFriend")]
    public async Task<IActionResult> RemoveFriend([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "friends/remove/{uuid}")] HttpRequest req, string uuid)
    {
        var success = await firebaseService.RemoveFriendAsync(req, uuid);
        return success == true ? new OkResult() : success == false ? new BadRequestResult() : new UnauthorizedResult();
    }

    [Function("UploadModpack")]
    public async Task<IActionResult> UploadModpack([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "modpack/upload")] HttpRequest req)
    {
        var data = await firebaseService.GetOrRegisterUserAsync(req);
        if (data == null || data.Value.Item1 == null) return new UnauthorizedObjectResult(null);
        var (validData, user) = data.Value;

        if (data != null && validData != null)
        {
            var uploadData = await firebaseService.UploadModpackAsync(req, validData);
            if (uploadData.modpack != null)
            {
                return new OkObjectResult(new UploadData(uploadData.modpack, uploadData.uploadUrl));
            }
        }
        return new BadRequestResult();
    }

    [Function("DeleteModpack")]
    public async Task<IActionResult> DeleteModpack([HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "modpack/delete")] HttpRequest req)
    {
        var data = await firebaseService.GetOrRegisterUserAsync(req);
        if (data == null || data.Value.Item1 == null) return new UnauthorizedResult();
        var (validData, user) = data.Value;

        if (data != null && validData != null)
        {
            bool? success = await firebaseService.DeleteModpackAsync(req, validData);
            if (success != null)
            {
                return new OkResult();
            }
        }
        return new BadRequestResult();
    }
    [Function("ShareModpack")]
    public async Task<IActionResult> ShareModpack([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "modpack/share")] HttpRequest req)
    {
        var data = await firebaseService.GetOrRegisterUserAsync(req);
        if (data == null || data.Value.Item1 == null) return new UnauthorizedResult();
        var (validData, user) = data.Value;

        if (data != null && validData != null)
        {
            var success = await firebaseService.ShareModpackAsync(req, validData);
            if (success)
            {
                return new OkResult();
            }
        }
        return new BadRequestResult();
    }
}
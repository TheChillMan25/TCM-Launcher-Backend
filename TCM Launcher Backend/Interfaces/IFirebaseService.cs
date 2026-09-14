using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Http;
using TCM_Launcher_Backend.Model;
using TCML_Class_library;

namespace TCM_Launcher_Backend.Interfaces
{
    public interface IFirebaseService
    {
        Task<(MinecraftProfileResponse?, FirestoreUser?)?> GetOrRegisterUserAsync(HttpRequest req);
        Task<FirestoreModpack?> UploadModpackAsync(HttpRequest req, MinecraftProfileResponse? validData = null);
        Task<List<FirestoreUser>> SearchUsersAsync(HttpRequest req, MinecraftProfileResponse? validData = null);
        Task<FirestoreRequest?> SendFriendRequestAsync(HttpRequest req, string targetUuid);
        Task<bool> UpdateRequestAsync(HttpRequest req, string requestId, bool value);
        Task<bool?> RemoveFriendAsync(HttpRequest req, string uuid);
        Task<bool?> DeleteModpackAsync(HttpRequest req, MinecraftProfileResponse? validData = null);
        Task<bool> ShareModpackAsync(HttpRequest req, MinecraftProfileResponse? validData = null, WriteBatch? batch = null, FirestoreModpack? modpack = null);
    }
}

using Google.Cloud.Firestore;
using Google.Cloud.Storage.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TCM_Launcher_Backend.Interfaces;
using TCM_Launcher_Backend.Model;
using TCML_Class_library;

namespace TCM_Launcher_Backend.Services
{
    public class FirebaseService : IFirebaseService
    {
        private readonly HttpClient client;
        private readonly FirestoreDb firestoreDb;
        private readonly StorageClient storageClient;
        private readonly IConfiguration configuration;
        private readonly UrlSigner? urlSigner;
        public FirebaseService(HttpClient client, FirestoreDb firestoreDb, StorageClient storageClient, IConfiguration configuration, UrlSigner? urlSigner = null)
        {
            this.client = client;
            this.firestoreDb = firestoreDb;
            this.storageClient = storageClient;
            this.configuration = configuration;
            this.urlSigner = urlSigner;
        }

        public async Task<(MinecraftProfileResponse?, FirestoreUser?)?> GetOrRegisterUserAsync(HttpRequest req)
        {
            var validData = await ValidateMinecraftTokenAsync(req);
            
            if(validData == null || string.IsNullOrEmpty(validData.UUID) || string.IsNullOrEmpty(validData.Name))
            {
                return null;
            }

            string? uuid = validData.UUID;
            string? uName = validData.Name;

            try
            {
                var userDocRef = firestoreDb.Collection("users").Document(uuid);
                var snapShot = await userDocRef.GetSnapshotAsync();

                var user = new FirestoreUser();

                if (!snapShot.Exists)
                {
                    user = new FirestoreUser
                    {
                        UUID = uuid,
                        Username = uName,
                        Username_Lower = uName.ToLowerInvariant(),
                        CreatedAt = Timestamp.GetCurrentTimestamp(),
                        LastLoginAt = Timestamp.GetCurrentTimestamp(),
                    };
                    await userDocRef.SetAsync(user);
                }
                else
                {
                    user = snapShot.ConvertTo<FirestoreUser>();
                    user.Username = uName;
                    user.Username_Lower = uName.ToLowerInvariant();
                    user.LastLoginAt = Timestamp.GetCurrentTimestamp(); ;
                    await userDocRef.SetAsync(user, SetOptions.MergeFields("username", "username_lower", "lastLoginAt"));
                }

                return (new MinecraftProfileResponse { UUID = uuid, Name = uName}, user);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return null;
            }
        }

        public async Task<List<FirestoreUser>> SearchUsersAsync(HttpRequest req, MinecraftProfileResponse? validData = null)
        {
            if (validData == null) validData = await ValidateMinecraftTokenAsync(req);
            if (validData == null || string.IsNullOrEmpty(validData.UUID) || string.IsNullOrEmpty(validData.Name))
            {
                return null;
            }

            string? username = req.Query["username"];
            string searchLower = username.Trim().ToLowerInvariant();

            var userDocTask = firestoreDb.Collection("users").Document(validData.UUID).GetSnapshotAsync();
            var pendingRequestsTask = firestoreDb.Collection("requests")
                .WhereEqualTo("sender", validData.UUID)
                .WhereEqualTo("status", FirestoreRequestStatus.PENDING)
                .GetSnapshotAsync();
            var usersQueryTask = firestoreDb.Collection("users")
                .WhereGreaterThanOrEqualTo("username_lower", searchLower)
                .WhereLessThan("username_lower", searchLower + "\uf8ff")
                .Limit(20)
                .GetSnapshotAsync();

            await Task.WhenAll(userDocTask, pendingRequestsTask, usersQueryTask);

            var userDoc = userDocTask.Result;
            var pendingRequests = pendingRequestsTask.Result;
            var matchingUsers = usersQueryTask.Result;

            FirestoreUser userData;

            var excludeIds = new HashSet<string> { validData.UUID };

            if (userDoc.Exists)
            {
                userData = userDoc.ConvertTo<FirestoreUser>();
                if(userData.Friends != null)
                {
                    foreach (var friend in userData.Friends) excludeIds.Add(friend.UUID);
                }
            }

            foreach (var reqDoc in pendingRequests.Documents)
            {
                if (reqDoc.ContainsField("target"))
                {
                    excludeIds.Add(reqDoc.GetValue<string>("target"));
                }
            }

            var list = matchingUsers.Documents
                .Where(doc => !excludeIds.Contains(doc.Id))
                .Select(doc => doc.ConvertTo<FirestoreUser>()).ToList();
            return list;
        }

        public async Task<FirestoreRequest?> SendFriendRequestAsync(HttpRequest req, string targetUuid)
        {
            var validData = await ValidateMinecraftTokenAsync(req);
            if (validData == null || string.IsNullOrEmpty(validData.UUID) || string.IsNullOrEmpty(validData.Name))
            {
                return null;
            }
            string senderUUID = validData.UUID;
            string senderName = validData.Name;

            try
            {
                DocumentReference requestDocRef = firestoreDb.Collection("requests").Document();

                var newRequest = new FirestoreRequest
                {
                    Id = requestDocRef.Id,
                    Sender = senderUUID,
                    SenderName = senderName,
                    Target = targetUuid,
                    RequestType = FirestoreRequestType.FRIEND_REQUEST,
                    CreatedAt = Timestamp.GetCurrentTimestamp(),
                    Status = FirestoreRequestStatus.PENDING,
                };

                var success = await requestDocRef.SetAsync(newRequest);
                return success != null ? newRequest : null;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return null;
            }
        }

        public async Task<bool> UpdateRequestAsync(HttpRequest req, string requestId, bool value)
        {
            var validData = await ValidateMinecraftTokenAsync(req);
            if(validData == null) return false;
            try
            {
                DocumentReference requestRef = firestoreDb.Collection("requests").Document(requestId);
                await requestRef.SetAsync(new FirestoreRequest
                {
                    Status = value ? FirestoreRequestStatus.ACCEPTED : FirestoreRequestStatus.REJECTED,
                }, 
                SetOptions.MergeFields("status"));
                return true;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        public async Task<bool?> RemoveFriendAsync(HttpRequest req, string uuid)
        {
            var validData = await ValidateMinecraftTokenAsync(req);
            if (validData == null) return null;

            try
            {
                var userDocRef = firestoreDb.Collection("users").Document(validData.UUID);
                var userDoc = await userDocRef.GetSnapshotAsync();
                if (!userDoc.Exists) return false;
                var userData = userDoc.ConvertTo<FirestoreUser>();
                await userDocRef.SetAsync(new FirestoreUser
                {
                    Friends = userData.Friends.Where(f => f.UUID != uuid).ToList(),
                }, 
                SetOptions.MergeFields("friends"));
                return true;
            }
            catch (Exception ex)
            {
                return null;
            }
        }
        private async Task<bool> IsEmulatorRunningAsync(string emulatorHost)
        {
            try
            {
                var uri = new Uri(emulatorHost.StartsWith("http") ? emulatorHost : $"http://{emulatorHost}");
                using var tcp = new System.Net.Sockets.TcpClient();
                var connectTask = tcp.ConnectAsync(uri.Host, uri.Port);
                var timeoutTask = Task.Delay(300);
                var completed = await Task.WhenAny(connectTask, timeoutTask);
                return completed == connectTask && tcp.Connected;
            }
            catch
            {
                return false;
            }
        }
        private async Task<string?> GenerateSignedUrlForUpload(string storagePath)
        {
            try
            {
                string bucketName = configuration["STORAGE_BUCKET_NAME"] ?? "tcm-launcher.firebasestorage.app";
                string? emulatorHost = configuration["STORAGE_EMULATOR_HOST"];

                if (!string.IsNullOrEmpty(emulatorHost) && await IsEmulatorRunningAsync(emulatorHost))
                {
                    string host = emulatorHost.TrimEnd('/');
                    if (!host.StartsWith("http://") && !host.StartsWith("https://"))
                    {
                        host = $"http://{host}";
                    }
                    string encodedPath = Uri.EscapeDataString(storagePath);
                    return $"{host}/v0/b/{bucketName}/o/{encodedPath}";
                }

                if (urlSigner != null)
                {
                    return await urlSigner.SignAsync(
                        bucketName,
                        storagePath,
                        TimeSpan.FromMinutes(15),
                        HttpMethod.Put
                    );
                }
                return null;
            }
            catch (Exception ex)
            {
                throw;
            }
        }

        public async Task<UploadData> UploadModpackAsync(HttpRequest req, MinecraftProfileResponse? validData = null)
        {
            if (validData == null) validData = await ValidateMinecraftTokenAsync(req);
            if (validData == null || string.IsNullOrEmpty(validData.UUID) || string.IsNullOrEmpty(validData.Name))
            {
                return new UploadData(null, null);
            }

            string? uuid = validData.UUID;
            string? uName = validData.Name;

            var form = await req.ReadFormAsync();

            string modpackJson = form["modpack"];
            var modpack = JsonSerializer.Deserialize<FirestoreModpack>(modpackJson);
            bool isUpdate = modpack?.Id != null;
            string packId = modpack?.Id == null ? Guid.NewGuid().ToString() : modpack.Id;
            List<string>? sharedWith = JsonSerializer.Deserialize<List<string>>(form["friends"]);

            string storagePath = $"modpacks/{uuid}/{packId}/{modpack.Name}.tcmp";

            try
            {
                var batch = firestoreDb.StartBatch();
                FirestoreModpack? firestoreModpack = null;
                var packDockRef = firestoreDb.Collection("modpacks").Document(packId);
                var snapshot = await packDockRef.GetSnapshotAsync();
                if (isUpdate && snapshot.Exists)
                {
                    firestoreModpack = snapshot.ConvertTo<FirestoreModpack>();
                    if (firestoreModpack.OwnerUUID != uuid) return new UploadData(null, null);
                    if (firestoreModpack.Name != modpack.Name) firestoreModpack.Name = modpack.Name;
                    firestoreModpack.ReleaseNumber++;
                    string friendsJson = form["friends"];
                    var friends = JsonSerializer.Deserialize<List<string>>(friendsJson) ?? [];
                    var sharedWithAlready = firestoreModpack.SharedWith ?? [];
                    var missing = friends.Where(f => !sharedWithAlready.Contains(f)).ToList();
                    batch.Set(packDockRef, firestoreModpack);
                    if (missing.Count > 0)
                    {
                        await ShareModpackAsync(req, validData, batch, firestoreModpack);
                    }
                    else await batch.CommitAsync();
                }
                else
                {
                    firestoreModpack = new FirestoreModpack
                    {
                        Id = packId,
                        Name = modpack.Name,
                        LoaderType = modpack.LoaderType,
                        Version = modpack.Version,
                        OwnerUUID = uuid,
                        OwnerName = uName,
                        StoragePath = storagePath,
                        FileSize = 0,
                        CreatedAt = Timestamp.GetCurrentTimestamp(),
                        SharedWith = new List<string>()
                    };
                    batch.Create(packDockRef, firestoreModpack);
                    await ShareModpackAsync(req, validData, batch, firestoreModpack);
                }
                string uploadUrl = await GenerateSignedUrlForUpload(storagePath);

                return new UploadData(firestoreModpack, uploadUrl);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return new UploadData(null, null);
            }
        }

        private async Task<MinecraftProfileResponse?> ValidateMinecraftTokenAsync(HttpRequest req)
        {
            string url = "https://api.minecraftservices.com/minecraft/profile";

            try
            {
                string? authHeader = req.Headers["Authorization"];

                if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
                {
                    return null;
                }

                string accessToken = authHeader.Substring("Bearer ".Length);
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                var response = await client.SendAsync(request);

                if (!response.IsSuccessStatusCode) return null;

                var profile = await response.Content.ReadFromJsonAsync<MinecraftProfileResponse>();

                return profile;
            }
            catch
            {
                return null;
            }
        }

        public async Task<bool?> DeleteModpackAsync(HttpRequest req, MinecraftProfileResponse? validData = null)
        {
            if (validData == null) validData = await ValidateMinecraftTokenAsync(req);
            if (validData == null || string.IsNullOrEmpty(validData.UUID) || string.IsNullOrEmpty(validData.Name))
            {
                return null;
            }

            string? uuid = validData.UUID;
            string? uName = validData.Name;

            var form = await req.ReadFormAsync();

            string packId = form["packId"];
            string storagePath = form["storagePath"];

            string bucket = configuration["STORAGE_BUCKET_NAME"];
            await storageClient.DeleteObjectAsync(bucket, storagePath);
            var modpackDocRef = firestoreDb.Collection("modpacks").Document(packId);
            await modpackDocRef.DeleteAsync();
            return true;
        }

        public async Task<bool> ShareModpackAsync(HttpRequest req, MinecraftProfileResponse? validData = null, WriteBatch? batch = null, FirestoreModpack? modpack = null)
        {
            try
            {
                if (validData == null) validData = await ValidateMinecraftTokenAsync(req);
                if (validData == null || string.IsNullOrEmpty(validData.UUID) || string.IsNullOrEmpty(validData.Name))
                {
                    return false;
                }

                string? uuid = validData.UUID;
                string? uName = validData.Name;

                if (batch == null) batch = firestoreDb.StartBatch();

                var form = await req.ReadFormAsync();

                if (modpack == null)
                {
                    string modpackJson = form["modpack"];
                    var inputModpack = JsonSerializer.Deserialize<FirestoreModpack>(modpackJson);
                    if (inputModpack == null || string.IsNullOrEmpty(inputModpack.Id)) return false;

                    var packDoc = await firestoreDb.Collection("modpacks").Document(inputModpack.Id).GetSnapshotAsync();
                    if (!packDoc.Exists) return false;

                    modpack = packDoc.ConvertTo<FirestoreModpack>();
                    if (modpack == null || modpack.OwnerUUID != uuid) return false;
                }
                string friendsJson = form["friends"];
                var sharedWith = JsonSerializer.Deserialize<List<string>>(friendsJson) ?? [];
                var sharedWithAlready = modpack.SharedWith ?? [];

                var missing = sharedWith.Where(f => !sharedWithAlready.Contains(f)).ToList();

                foreach (string targetUuid in missing)
                {
                    var shareRequestRef = firestoreDb.Collection("requests").Document();
                    var shareRequest = new FirestoreRequest
                    {
                        Id = shareRequestRef.Id,
                        Sender = uuid,
                        SenderName = uName,
                        RequestType = FirestoreRequestType.SHARED_MODPACK,
                        Status = FirestoreRequestStatus.PENDING,
                        Target = targetUuid,
                        ModpackId = modpack.Id,
                        CreatedAt = Timestamp.GetCurrentTimestamp(),
                    };
                    batch.Create(shareRequestRef, shareRequest);
                }

                await batch.CommitAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return false;
            }
        }
    }
}

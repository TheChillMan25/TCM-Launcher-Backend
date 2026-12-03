using Google.Cloud.Firestore;
using System.ComponentModel.DataAnnotations.Schema;

namespace TCML_Class_library
{
    public record UploadData(FirestoreModpack? modpack, string? uploadUrl);
    [FirestoreData]
    public class FirestoreUser
    {
        [FirestoreProperty("uuid")]
        public string UUID { get; set; }
        [FirestoreProperty("username")]
        public string Username { get; set; }
        [FirestoreProperty("username_lower")]
        public string Username_Lower { get; set; }
        [FirestoreProperty("friends")]
        public List<FirestoreUser> Friends { get; set; } = new();
        [FirestoreProperty("createdAt")]
        public Timestamp CreatedAt { get; set; } = Timestamp.GetCurrentTimestamp();
        [FirestoreProperty("lastLoginAt")]
        public Timestamp LastLoginAt { get; set; } = Timestamp.GetCurrentTimestamp();
    }

    [FirestoreData]
    public class FirestoreRequest
    {
        [FirestoreDocumentId]
        public string Id { get; set; }
        [FirestoreProperty("requestType")]
        public FirestoreRequestType RequestType { get; set; }
        [FirestoreProperty("sender")]
        public string Sender { get; set; }
        [FirestoreProperty("senderName")]
        public string SenderName { get; set; }
        [FirestoreProperty("target")]
        public string Target { get; set; }
        [FirestoreProperty("createdAt")]
        public Timestamp CreatedAt { get; set; }
        [FirestoreProperty("status")]
        public FirestoreRequestStatus Status { get; set; }
        [FirestoreProperty("modpackId")]
        public string? ModpackId { get; set; }
    }

    public enum FirestoreRequestType
    {
        FRIEND_REQUEST, SHARED_MODPACK
    }

    public enum FirestoreRequestStatus
    {
        PENDING, ACCEPTED, REJECTED
    }

    [FirestoreData]
    public class FirestoreModpack
    {
        [FirestoreProperty("id")]
        public string Id { get; set; }
        [FirestoreProperty("name")]
        public string Name { get; set; }
        [FirestoreProperty("loaderType")]
        public LoaderType LoaderType { get; set; }
        [FirestoreProperty("version")]
        public string Version { get; set; }
        [FirestoreProperty("ownerUUID")]
        public string OwnerUUID { get; set; }
        [FirestoreProperty("ownerName")]
        public string OwnerName { get; set; }
        [FirestoreProperty("storagePath")]
        public string StoragePath { get; set; }
        [FirestoreProperty("fileSize")]
        public long FileSize { get; set; }
        [FirestoreProperty("createdAt")]
        [NotMapped]
        public Timestamp CreatedAt { get; set; }
        [FirestoreProperty("sharedWith")]
        [NotMapped]
        public List<string> SharedWith { get; set; }
        [FirestoreProperty("releaseNumber")]
        public uint ReleaseNumber { get; set; } = 1;
    }

    public class FirestoreShareModpackPayload
    {
        public string PackId { get; set; }
        public List<string> TargetUuids { get; set; }
    }
}

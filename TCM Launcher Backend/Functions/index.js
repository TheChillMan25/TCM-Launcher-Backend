/**
 * Import function triggers from their respective submodules:
 *
 * const {onCall} = require("firebase-functions/v2/https");
 * const {onDocumentWritten} = require("firebase-functions/v2/firestore");
 *
 * See a full list of supported triggers at https://firebase.google.com/docs/functions
 */

const {setGlobalOptions} = require("firebase-functions");
const {onRequest} = require("firebase-functions/https");
const logger = require("firebase-functions/logger");
const {onDocumentUpdated, onDocumentDeleted} = require("firebase-functions/v2/firestore");
const admin = require("firebase-admin");
const { getFirestore, FieldValue } = require("firebase-admin/firestore");
const { event } = require("firebase-functions/v1/analytics");

if(!admin.apps.length){
    admin.initializeApp();
}

const db = getFirestore();

setGlobalOptions({ maxInstances: 10 });

// Create and deploy your first functions
// https://firebase.google.com/docs/functions/get-started

// exports.helloWorld = onRequest((request, response) => {
//   logger.info("Hello logs!", {structuredData: true});
//   response.send("Hello from Firebase!");
// });

const RequestType = {
    FRIEND_REQUEST: 0, SHARE_MODPACK: 1
};
const RequestStatus = {
    PENDING: 0, ACCEPTED: 1, REJECTED: 2
}

exports.manageRequests = onDocumentUpdated("requests/{requestId}", async (event) => {
    const beforeData = event.data.before.data();
    const afterData = event.data.after.data();
    
    const isStatusChanged = beforeData.status === RequestStatus.PENDING 
            && (afterData.status === RequestStatus.ACCEPTED || afterData.status === RequestStatus.REJECTED);

    if(!isStatusChanged) return;

    const batch = db.batch();

    if(beforeData.requestType == RequestType.FRIEND_REQUEST 
        && beforeData.status === RequestStatus.PENDING 
        && (afterData.status === RequestStatus.ACCEPTED || afterData.status === RequestStatus.REJECTED))
    {
        if(afterData.status == RequestStatus.ACCEPTED){
            const senderUUID = afterData.sender;
            const targetUUID = afterData.target;
            const senderRef = db.collection("users").doc(senderUUID);
            const targetRef = db.collection("users").doc(targetUUID);
    
            const [senderSnap, targetSnap] = await Promise.all([senderRef.get(), targetRef.get()]);

            if(senderSnap.exists && targetSnap.exists){
                const senderData = senderSnap.data();
                const targetData = targetSnap.data();

                batch.update(senderRef, {
                    friends: FieldValue.arrayUnion({
                        uuid: targetUUID,
                        username: targetData.username,
                    })
                });
                batch.update(targetRef, {
                    friends: FieldValue.arrayUnion({
                        uuid: senderUUID,
                        username: senderData.username,
                    })
                });
            }
        }
    }
    else if(beforeData.requestType === RequestType.SHARE_MODPACK
        && beforeData.status === RequestStatus.PENDING
        && (afterData.status === RequestStatus.ACCEPTED || afterData.status === RequestStatus.REJECTED))
    {
        if(afterData.status === RequestStatus.ACCEPTED){
            const modpackDocRef = db.collection("modpacks").doc(afterData.modpackId);
            const modpackSnap = await modpackDocRef.get();
            if(modpackSnap.exists){
                batch.update(modpackDocRef, {
                    sharedWith: FieldValue.arrayUnion(afterData.target)
                });
            }
        }
    }
        
    batch.delete(event.data.after.ref);
    await batch.commit();
});

exports.removeRemovedFriend = onDocumentUpdated("users/{userId}", async (event) => {
    const beforeData = event.data.before.data();
    const afterData = event.data.after.data();

    if(beforeData.friends?.length > afterData.friends?.length){
        const userId = event.params.userId;
        
        const afterUuids = afterData.friends.map(f => f.uuid);

        const removedFriends = beforeData.friends.filter(f => !afterUuids.includes(f.uuid));

        for (const removedFriend of removedFriends){
            const removedFriendRef = db.collection("users").doc(removedFriend.uuid);
            const removedFriendSnap = await removedFriendRef.get();

            if(!removedFriendSnap.exists) continue;

            const removedFriendData = removedFriendSnap.data();
            const removedFriendFriends = removedFriendData?.friends || [];

            if(!removedFriendFriends.some(f => f.uuid === userId)) continue;

            const updatedFriendList = removedFriendData.friends.filter(f => f.uuid !== userId);

            await removedFriendRef.update({
                friends: updatedFriendList
            });
        }
    }
});

exports.deleteModpackShareRequests = onDocumentDeleted("modpacks/{packId}", async (event) => {
    const packId = event.params.packId;

    const requestQuery = db.collection("requests").where("modpackId", "==", packId);
    const querySnapshot = await requestQuery.get();

    if(querySnapshot.empty) return;

    const batch = db.batch();
    querySnapshot.docs.forEach(doc => batch.delete(doc.ref));
    await batch.commit();
});
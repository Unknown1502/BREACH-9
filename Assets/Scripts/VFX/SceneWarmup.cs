using Breach.Gameplay;
using UnityEngine;

namespace Breach.VFX
{
    // Wakes and draws everything once while the game loads. Otherwise the first visitor pays for it:
    // characters set themselves up, and their graphics load from disk, the first time a door opens.
    public static class SceneWarmup
    {
        public static void Run(Camera view, RoomTemplate[] rooms)
        {
            RenderTexture target = RenderTexture.GetTemporary(128, 72, 24);
            Transform eye = view.transform;
            Vector3 position = eye.position;
            Quaternion rotation = eye.rotation;
            RenderTexture previous = view.targetTexture;
            view.targetTexture = target;
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i].SetShown(true);
                rooms[i].WakeCast();
                eye.position = rooms[i].transform.position + new Vector3(0f, 1.6f, -8f);
                eye.rotation = Quaternion.identity;
                view.Render();
                // The room manager puts the cast away again when it resets the rooms.
                rooms[i].SetShown(false);
            }

            view.targetTexture = previous;
            eye.SetPositionAndRotation(position, rotation);
            RenderTexture.ReleaseTemporary(target);
        }
    }
}

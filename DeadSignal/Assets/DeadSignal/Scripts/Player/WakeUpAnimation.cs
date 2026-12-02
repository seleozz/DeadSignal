using UnityEngine;

namespace DeadSignal
{
    // Camera choreography while input and character collision are suspended.
    internal sealed class WakeUpAnimation
    {
        internal const float Duration = 4.3f;
        private readonly Transform camera;
        private readonly CharacterController controller;
        private readonly bool restoreController;
        private readonly Vector3 standingCameraLocal;
        private readonly Vector3[] positions;
        private readonly Quaternion[] rotations;

        private WakeUpAnimation(Transform player, Camera view, CharacterController character, BoxCollider bed)
        {
            camera = view.transform;
            controller = character;
            restoreController = controller.enabled;
            standingCameraLocal = camera.localPosition;
            controller.enabled = false;

            Transform frame = bed.transform;
            Vector3 center = bed.center;
            Vector3 size = bed.size;
            Vector3 towardsFeet = Vector3.ProjectOnPlane(frame.forward, Vector3.up).normalized;
            Vector3 towardsRoom = -Vector3.ProjectOnPlane(frame.right, Vector3.up).normalized;
            Quaternion forward = Quaternion.LookRotation(towardsFeet, Vector3.up);
            Quaternion outward = Quaternion.LookRotation(towardsRoom, Vector3.up);
            // Rest over the middle of the room-side pillow, close to its surface.
            Vector3 pillow = frame.TransformPoint(center + new Vector3(-size.x * 0.18f, size.y * 0.10f, -size.z * 0.36f));
            Vector3 seated = frame.TransformPoint(center + new Vector3(-size.x * 0.2f, size.y * 0.18f, -size.z * 0.08f)) + Vector3.up * 0.55f;
            Vector3 edge = frame.TransformPoint(center + new Vector3(-size.x * 0.46f, size.y * 0.18f, -size.z * 0.08f)) + Vector3.up * 0.48f;
            Vector3 standing = frame.TransformPoint(center + new Vector3(-size.x * 0.5f, 0f, -size.z * 0.08f))
                + towardsRoom * (controller.radius + 0.2f);
            standing.y = bed.bounds.min.y + 0.04f;
            player.SetPositionAndRotation(standing, outward);

            positions = new[] { pillow + Vector3.up * 0.12f, seated, edge, player.TransformPoint(standingCameraLocal) };
            rotations = new[]
            {
                forward * Quaternion.Euler(-76f, 0f, -7f),
                Quaternion.Slerp(forward, outward, 0.35f) * Quaternion.Euler(12f, 0f, -3f),
                outward * Quaternion.Euler(25f, 0f, 3f),
                outward
            };
            Evaluate(0f);
        }

        internal static WakeUpAnimation TryCreate(Transform player, Camera view, CharacterController character)
        {
            var bed = GameObject.Find("Furniture/Blender Bed");
            if (bed == null || !bed.TryGetComponent(out BoxCollider collider)) return null;
            return new WakeUpAnimation(player, view, character, collider);
        }

        internal void Evaluate(float seconds)
        {
            // First see the ceiling, then sit up, turn to the edge, and stand.
            int segment;
            float t;
            if (seconds < 0.8f) { segment = 0; t = 0f; }
            else if (seconds < 2.1f) { segment = 0; t = (seconds - 0.8f) / 1.3f; }
            else if (seconds < 3.1f) { segment = 1; t = (seconds - 2.1f); }
            else { segment = 2; t = (seconds - 3.1f) / 1.2f; }
            t = Mathf.SmoothStep(0f, 1f, t);
            Vector3 position = Vector3.Lerp(positions[segment], positions[segment + 1], t);
            Quaternion rotation = Quaternion.Slerp(rotations[segment], rotations[segment + 1], t);
            float sway = Mathf.Sin(t * Mathf.PI) * 0.025f;
            camera.SetPositionAndRotation(position + Vector3.up * sway, rotation);
        }

        internal void Complete()
        {
            camera.localPosition = standingCameraLocal;
            camera.localRotation = Quaternion.identity;
            controller.enabled = restoreController;
        }
    }
}

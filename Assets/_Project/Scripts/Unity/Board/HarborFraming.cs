using UnityEngine;

namespace Tower.Unity.View
{
    // Save the playable camera independently from the title and result compositions.
    internal sealed class HarborFraming
    {
        private readonly Camera camera;
        private readonly PlanetMeshBuilder board;
        private readonly PlanetSpin spin;
        private Vector3 home;
        private Quaternion forward;
        private Vector3 from;
        private Quaternion fromRotation;
        private Quaternion titlePose;
        private Quaternion endPose, cityPose;
        private bool turnCity;
        private float elapsed;
        private bool title;
        private bool saved;
        private bool side;
        private float approach;
        private float aspect;
        private const float Duration = .86f;

        internal HarborFraming(Camera camera, PlanetMeshBuilder board, PlanetSpin spin)
        {
            this.camera = camera;
            this.board = board;
            this.spin = spin;
        }

        private void Save()
        {
            if (saved) return;
            home = camera.transform.position;
            forward = camera.transform.rotation;
            saved = true;
        }

        internal void Title()
        {
            if (!camera || !board || !spin) return;
            Save();
            titlePose = spin.transform.rotation;
            spin.transform.rotation = Quaternion.AngleAxis(9, camera.transform.forward)
                * Quaternion.AngleAxis(12, camera.transform.right)
                * Quaternion.AngleAxis(150, camera.transform.up) * titlePose;
            camera.transform.position = Position(Mathf.Min(.64f, .83f * camera.aspect));
            title = true;
        }

        internal void Results(bool animate)
        {
            if (!camera || !board) return;
            if (approach > 0) Restore();
            Save();
            from = camera.transform.position;
            fromRotation = camera.transform.rotation;
            if (animate && spin && !spin.IsTransitioning)
            {
                turnCity = true;
                endPose = spin.transform.rotation;
                cityPose = Quaternion.AngleAxis(-15, camera.transform.right)
                    * Quaternion.AngleAxis(-24, camera.transform.up) * endPose;
            }
            elapsed = animate ? 0f : Duration;
            side = true;
            Compose();
        }

        // Size the city to fit the available height or the narrower free width.
        private Vector3 Position(float fraction)
        {
            Vector3 center = board.transform.position;
            float radius = board.transform.TransformVector(Vector3.right * board.radius).magnitude;
            float slope = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * fraction;
            float distance = radius * 1.31f * Mathf.Sqrt(1 + 1 / (slope * slope));
            return center + (home - center).normalized * distance;
        }

        private void Compose()
        {
            aspect = camera.aspect;
            float shift = Mathf.Min(.15f, .26f / aspect);
            float yaw = Mathf.Atan(2 * shift * aspect * Mathf.Tan(.5f * camera.fieldOfView * Mathf.Deg2Rad));
            float t = Mathf.SmoothStep(0, 1, elapsed / Duration);
            if (turnCity && spin)
            {
                spin.transform.rotation = Quaternion.Slerp(endPose, cityPose, t);
                if (elapsed >= Duration) turnCity = false;
            }
            var target = Position(Mathf.Min(.79f, .60f * aspect));
            camera.transform.SetPositionAndRotation(Vector3.Lerp(from, target, t),
                Quaternion.Slerp(fromRotation, forward * Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0), t));
        }

        internal void Tick()
        {
            if (approach > 0 && camera)
            {
                approach = Mathf.Max(0, approach - Time.deltaTime);
                if (approach == 0) saved = false;
                camera.transform.position = Vector3.Lerp(home, from, Mathf.SmoothStep(0, 1, approach / .42f));
            }
            if (title && spin && camera)
                spin.transform.Rotate(camera.transform.up, 3.6f * Time.deltaTime, Space.World);
            if (!side || !camera || (elapsed >= Duration && Mathf.Approximately(camera.aspect, aspect))) return;
            elapsed = Mathf.Min(Duration, elapsed + Time.deltaTime);
            Compose();
        }

        internal void Observe()
        {
            if (!side || !camera) return;
            turnCity = side = false;
            camera.transform.SetPositionAndRotation(Position(Mathf.Min(.83f, .88f * camera.aspect)), forward);
        }

        internal void Restore(bool enterGame = false)
        {
            approach = enterGame && title && camera ? .42f : 0;
            if (approach > 0) from = camera.transform.position;
            if (saved && camera && approach == 0) camera.transform.SetPositionAndRotation(home, forward);
            if (title && spin) spin.transform.rotation = titlePose;
            turnCity = title = side = false;
            saved = approach > 0;
        }
    }
}

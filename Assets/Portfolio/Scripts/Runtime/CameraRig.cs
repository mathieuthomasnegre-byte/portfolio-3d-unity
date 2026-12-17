using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Portfolio
{
    /// <summary>Caméra : cadrage par chambre, léger parallaxe au pointeur, rapprochement sur l'objet présenté.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera cam;
        [Tooltip("Champ vertical au format de référence.")]
        public float fieldOfView = 52f;
        [Tooltip("En dessous de ce format, le champ s'élargit pour garder toute la chambre à l'écran.")]
        public float referenceAspect = 1.6f;
        public float parallax = 0.3f;
        public float focusPull = 0.3f;
        public float focusZoom = 0.1f;
        [Tooltip("Décalage de l'objet présenté vers la droite de l'écran (fraction de la distance), pour qu'il ne passe pas sous la fiche.")]
        public float focusShift = 0f;
        [Tooltip("Recul au milieu d'un changement de chambre (fraction de la distance).")]
        public float transitionPullBack = 0.3f;
        [Tooltip("Prise de hauteur au milieu d'un changement de chambre, en mètres.")]
        public float transitionRise = 1.1f;

        Vector3 anchorPosition;
        Vector3 anchorLook;
        Vector3 focusPoint;
        bool hasFocus;
        float focusWeight;
        float pullBack;
        Vector2 sway;

        public void Snap(RoomController room)
        {
            // Le point visé suit le cadrage : d'une chambre à l'autre, la vue reste exactement la même.
            focusPoint += room.lookTarget.position - anchorLook;
            anchorPosition = room.cameraAnchor.position;
            anchorLook = room.lookTarget.position;
        }

        public void SetFocus(Vector3? point)
        {
            hasFocus = point.HasValue;
            if (point.HasValue) focusPoint = point.Value;
        }

        public IEnumerator MoveTo(RoomController room, float seconds)
        {
            Vector3 fromPosition = anchorPosition, fromLook = anchorLook;
            Vector3 toPosition = room.cameraAnchor.position, toLook = room.lookTarget.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float e = t * t * t * (t * (6f * t - 15f) + 10f);
                anchorPosition = Vector3.Lerp(fromPosition, toPosition, e);
                anchorLook = Vector3.Lerp(fromLook, toLook, e);
                // Recul et prise de hauteur au milieu du trajet : on quitte une chambre avant d'entrer dans l'autre.
                float arc = Mathf.Sin(t * Mathf.PI);
                pullBack = arc * transitionPullBack;
                anchorPosition += Vector3.up * (arc * transitionRise);
                yield return null;
            }
            anchorPosition = toPosition;
            anchorLook = toLook;
            pullBack = 0f;
        }

        /// <summary>Entrée en scène : la caméra part de plus loin et se pose sur son cadrage.</summary>
        public IEnumerator Settle(float from, float seconds)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float e = 1f - Mathf.Pow(1f - t, 3f);
                pullBack = Mathf.Lerp(from, 0f, e);
                yield return null;
            }
            pullBack = 0f;
        }

        public void SetPullBack(float value) => pullBack = value;

        void LateUpdate()
        {
            Vector2 target = Vector2.zero;
            if (Pointer.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 p = Pointer.current.position.ReadValue();
                target = new Vector2(p.x / Screen.width - 0.5f, p.y / Screen.height - 0.5f) * 2f;
                target = Vector2.ClampMagnitude(target, 1.5f);
            }
            float k = 1f - Mathf.Exp(-3f * Time.deltaTime);
            sway = Vector2.Lerp(sway, target, k);
            focusWeight = Mathf.Lerp(focusWeight, hasFocus ? 1f : 0f, k);
            Place(sway);
        }

        /// <summary>Place la caméra sans animation (utilisé aussi hors lecture, pour les captures).</summary>
        public void Place(Vector2 swayOffset)
        {
            if (!cam) return;
            Vector3 look = Vector3.Lerp(anchorLook, focusPoint, focusPull * focusWeight);
            Vector3 offset = anchorPosition - anchorLook;
            // Écran plus étroit (téléphone) : on élargit le champ au lieu de reculer, la caméra reste dans la pièce.
            float widen = Mathf.Max(referenceAspect / Mathf.Max(cam.aspect, 0.1f), 1f);
            float halfTan = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * widen;
            cam.fieldOfView = Mathf.Min(2f * Mathf.Atan(halfTan) * Mathf.Rad2Deg, 100f);
            Vector3 position = look + offset * (1f - focusZoom * focusWeight + pullBack);
            if (focusShift > 0f && focusWeight > 0.001f)
            {
                // Viser un peu à gauche de l'objet le fait glisser vers la droite de l'image, loin de la fiche.
                Vector3 right = Vector3.Cross(Vector3.up, look - position).normalized;
                Vector3 shift = right * (-focusShift * offset.magnitude * (1f - focusZoom) * focusWeight);
                look += shift;
                position += shift;
            }

            Quaternion facing = Quaternion.LookRotation(look - position);
            position += facing * new Vector3(swayOffset.x * parallax, swayOffset.y * parallax * 0.6f, 0f);
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position));
        }
    }
}

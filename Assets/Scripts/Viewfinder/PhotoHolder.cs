using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PhotoHolder : MonoBehaviour
{
    [SerializeField] private List<PhotoData> photos = new List<PhotoData>();
    [SerializeField] private bool consumeOnUse = true;
    [SerializeField] private float rollStep = 15f;
    [SerializeField, Range(0.3f, 1f)] private float photoOpacity = 0.9f;

    [Header("Equipped Preview (Bottom Right)")]
    [SerializeField] private bool showEquippedPreview = true;
    [SerializeField, ShowIfRange(60f, 350f, nameof(showEquippedPreview))] private float previewHeight = 140f;
    [SerializeField, ShowIfRange(0f, 80f, nameof(showEquippedPreview))] private float previewMargin = 20f;

    [Header("Bindings")]
    [SerializeField] private string raiseBinding = "<Mouse>/rightButton";
    [SerializeField] private string placeBinding = "<Mouse>/leftButton";
    [SerializeField] private string nextBinding = "<Keyboard>/tab";

    private InputAction raise, place, next, rotate;
    private Camera viewCamera;
    private int index;
    private float roll;
    private bool raised;

    private PhotoData Current => photos.Count > 0 ? photos[index] : null;

    private void Awake()
    {
        viewCamera = GetComponentInChildren<Camera>();
        raise = new InputAction("RaisePhoto", InputActionType.Button, raiseBinding);
        place = new InputAction("PlacePhoto", InputActionType.Button, placeBinding);
        next = new InputAction("NextPhoto", InputActionType.Button, nextBinding);
        rotate = new InputAction("RotatePhoto", InputActionType.Value, "<Mouse>/scroll/y");
    }

    private void OnEnable() { raise.Enable(); place.Enable(); next.Enable(); rotate.Enable(); }
    private void OnDisable() { raise.Disable(); place.Disable(); next.Disable(); rotate.Disable(); }
    private void OnDestroy() { raise.Dispose(); place.Dispose(); next.Dispose(); rotate.Dispose(); }

    public System.Action<GameObject, PhotoData> PhotoPlaced;

    public List<PhotoData> GetPhotosSnapshot() => new List<PhotoData>(photos);
    public int CurrentIndex => index;

    public void RestorePhotos(List<PhotoData> snapshot, int restoredIndex)
    {
        photos.Clear();
        if (snapshot != null) photos.AddRange(snapshot);
        index = photos.Count > 0 ? Mathf.Clamp(restoredIndex, 0, photos.Count - 1) : 0;
        roll = 0f;
        raised = false;
    }

    public void AddPhoto(PhotoData photo)
    {
        if (photo == null || photos.Contains(photo)) return;
        photos.Add(photo);
    }

    private void LateUpdate()
    {
        raised = Time.timeScale > 0f && Current != null && raise.IsPressed();

        if (next.WasPressedThisFrame() && photos.Count > 0)
        {
            index = (index + 1) % photos.Count;
            roll = 0f;
        }

        if (!raised) return;

        float scroll = rotate.ReadValue<float>();
        if (scroll != 0f) roll += Mathf.Sign(scroll) * rollStep;

        if (place.WasPressedThisFrame()) Place();
    }

    private void Place()
    {
        PhotoData photo = Current;
        Vector3 position = viewCamera.transform.position;
        Quaternion rotation = viewCamera.transform.rotation * Quaternion.Euler(0f, 0f, roll);
        Plane[] planes = photo.GetPlanes(position, rotation);

        foreach (var sliceable in FindObjectsByType<Sliceable>())
            sliceable.Carve(planes);

        GameObject spawned = Instantiate(photo.content, position, rotation);
        foreach (var sliceable in spawned.GetComponentsInChildren<Sliceable>())
            sliceable.Trim(planes);

        PhotoPlaced?.Invoke(spawned, photo);

        Physics.SyncTransforms();

        if (consumeOnUse)
        {
            photos.RemoveAt(index);
            index = 0;
        }
        roll = 0f;
        raised = false;
    }

    private void OnGUI()
    {
        if (Current == null || Current.image == null) return;

        if (!raised)
        {
            if (showEquippedPreview && Time.timeScale > 0f)
            {
                float h = previewHeight;
                float w = h * Current.aspect;
                var rect = new Rect(
                    Screen.width - w - previewMargin,
                    Screen.height - h - previewMargin,
                    w,
                    h);

                GUI.color = Color.white;
                GUI.DrawTexture(rect, Current.image.texture, ScaleMode.StretchToFill);
            }
            return;
        }

        float scale = Mathf.Tan(Current.verticalFov * 0.5f * Mathf.Deg2Rad)
                    / Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float height = Screen.height * scale;
        float width = height * Current.aspect;
        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        GUIUtility.RotateAroundPivot(-roll, center);
        GUI.color = new Color(1f, 1f, 1f, photoOpacity);
        GUI.DrawTexture(new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height),
            Current.image.texture, ScaleMode.StretchToFill);
    }
}

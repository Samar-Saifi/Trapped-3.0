using System.Reflection;
using UnityEngine;

[DefaultExecutionOrder(1000)]
public sealed class P4WallProbe : MonoBehaviour
{
    public Component player, interactor, hud;
    public Camera view;
    private string display, last;

    private static T Read<T>(Component owner, string member)
    {
        var type = owner.GetType();
        var property = type.GetProperty(member);
        if (property != null) return (T)property.GetValue(owner);
        return (T)type.GetField(member, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner);
    }

    public void Sample(string label)
    {
        var up = Read<Vector3>(player, "Up");
        var ray = Read<Transform>(interactor, "rayOrigin");
        var hit = Read<RaycastHit>(interactor, "CurrentHit");
        var focus = Read<Component>(interactor, "CurrentTarget");
        var panel = Read<GameObject>(hud, "promptPanel");
        var text = Read<Component>(hud, "prompt");
        var canvas = panel.GetComponentInParent<Canvas>(true);
        var visible = panel.activeInHierarchy && ((Behaviour)text).isActiveAndEnabled;
        string prompt = visible ? Read<string>(text, "text") : "hidden";
        string target = focus ? focus.GetType().Name + " " + focus.name : "none";
        string collider = hit.collider ? $"{hit.collider.name} {hit.collider.GetType().Name} L{hit.collider.gameObject.layer} trigger={hit.collider.isTrigger}" : "none";
        string status = focus ? Read<string>(focus,"InteractionPrompt") : "none";
        string key = target + prompt + collider;
        if (label == null && key == last) return;
        last = key;
        display = $"PLAYER {player.transform.position:F2} Up {up} gravity {-up} grounded {Read<bool>(player,"IsGrounded")}\n" +
            $"CAMERA {view.name} {view.transform.position:F2} forward {view.transform.forward:F3}\n" +
            $"INTERACTOR {((Behaviour)interactor).isActiveAndEnabled} ray {ray.position:F2} {ray.forward:F3} range {Read<float>(interactor,"interactDistance")}\n" +
            $"Hit {collider} at {hit.distance:F3} m\nFocus {target} / {status}\n" +
            $"UI panel {panel.activeInHierarchy} canvas {canvas.isActiveAndEnabled} text {prompt} shared prompt {Read<bool>(interactor,"RendersPrompt")}";
        string path = "";
        for (var node = hit.transform; node; node = node.parent) path = node.name + "/" + path;
        Debug.Log($"[WALL] {label ?? "focus"} {display.Replace("\n"," | ")} rotation={view.transform.rotation.eulerAngles:F2} hierarchy={path} mask={Read<LayerMask>(interactor,"interactableMask").value} triggerMode={Read<object>(interactor,"triggerInteraction")} radius={Read<float>(interactor,"castRadius")} canvas={canvas.renderMode}/{canvas.sortingOrder}");
    }

    private void LateUpdate() => Sample(null);

    private void OnGUI()
    {
        if (display == null) return;
        var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = Mathf.Max(11, Screen.height / 76) };
        GUI.Box(new Rect(8, Screen.height - style.fontSize * 8 - 12, Screen.width * .64f, style.fontSize * 8), display, style);
    }
}

using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(ShowIfAttribute), true)]
public class ShowIfDrawer : PropertyDrawer
{
    bool IsVisible(SerializedProperty property)
    {
        var attr = (ShowIfAttribute)attribute;
        string path = property.propertyPath;
        int dot = path.LastIndexOf('.');
        string prefix = dot >= 0 ? path.Substring(0, dot + 1) : string.Empty;

        foreach (string condition in attr.Conditions)
        {
            SerializedProperty flag = property.serializedObject.FindProperty(prefix + condition);
            if (flag != null && flag.propertyType == SerializedPropertyType.Boolean && !flag.boolValue)
                return false;
        }
        return true;
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (!IsVisible(property)) return -EditorGUIUtility.standardVerticalSpacing;
        return EditorGUI.GetPropertyHeight(property, label, true);
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (!IsVisible(property)) return;
        var attr = (ShowIfAttribute)attribute;

        EditorGUI.indentLevel++;
        if (attr.HasRange && property.propertyType == SerializedPropertyType.Float)
            EditorGUI.Slider(position, property, attr.Min, attr.Max, label);
        else if (attr.HasRange && property.propertyType == SerializedPropertyType.Integer)
            EditorGUI.IntSlider(position, property, Mathf.RoundToInt(attr.Min), Mathf.RoundToInt(attr.Max), label);
        else
            EditorGUI.PropertyField(position, property, label, true);
        EditorGUI.indentLevel--;
    }
}
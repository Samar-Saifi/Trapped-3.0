using System;
using UnityEngine;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
public class ShowIfAttribute : PropertyAttribute
{
    public readonly string[] Conditions;
    public bool HasRange { get; protected set; }
    public float Min { get; protected set; }
    public float Max { get; protected set; }

    public ShowIfAttribute(params string[] conditions) { Conditions = conditions; }
}

public class ShowIfRangeAttribute : ShowIfAttribute
{
    public ShowIfRangeAttribute(float min, float max, params string[] conditions) : base(conditions)
    {
        HasRange = true;
        Min = min;
        Max = max;
    }
}
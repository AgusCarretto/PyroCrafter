using System.Collections.Generic;
using PyroCrafter.Data;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>Makes throwaway assets and scene components, and cleans them all up at the end of a test.</summary>
    internal sealed class TestAssets
    {
        private readonly List<Object> _created = new();

        public T Asset<T>(params (string Field, object Value)[] values) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            Write(asset, values);
            return asset;
        }

        public T Scene<T>(params (string Field, object Value)[] values) where T : Component
        {
            var component = new GameObject(typeof(T).Name).AddComponent<T>();
            _created.Add(component.gameObject);
            Write(component, values);
            return component;
        }

        public SkillTreeSO Tree(params SkillNodeSO[] nodes)
        {
            var tree = Asset<SkillTreeSO>();
            var so = new SerializedObject(tree);
            so.FindProperty("nodes").arraySize = nodes.Length;
            for (var i = 0; i < nodes.Length; i++)
                so.FindProperty($"nodes.Array.data[{i}]").objectReferenceValue = nodes[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return tree;
        }

        public void DestroyAll()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        public static void Write(Object target, params (string Field, object Value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var property = so.FindProperty(field);
                switch (value)
                {
                    case int number: property.intValue = number; break;
                    case float number: property.floatValue = number; break;
                    case bool flag: property.boolValue = flag; break;
                    case string text: property.stringValue = text; break;
                    default: property.objectReferenceValue = (Object)value; break;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

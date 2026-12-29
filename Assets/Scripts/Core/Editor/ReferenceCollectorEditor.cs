using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    // 提供拖曳新增、選擇元件及檢查重複名稱與遺失引用的介面。
    [CustomEditor(typeof(ReferenceCollector))]
    public sealed class ReferenceCollectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var list = serializedObject.FindProperty("entries");
            bool scene = !EditorUtility.IsPersistent(target);
            var keys = new HashSet<string>();
            for (int i = 0; i < list.arraySize; i++)
            {
                var item = list.GetArrayElementAtIndex(i);
                var key = item.FindPropertyRelative("key");
                var obj = item.FindPropertyRelative("value");
                EditorGUILayout.BeginHorizontal();
                key.stringValue = EditorGUILayout.TextField(key.stringValue, GUILayout.Width(EditorGUIUtility.currentViewWidth * .31f));
                var value = EditorGUILayout.ObjectField(obj.objectReferenceValue, typeof(Object), scene);
                if (value != obj.objectReferenceValue)
                {
                    obj.objectReferenceValue = value;
                    if (value && string.IsNullOrWhiteSpace(key.stringValue)) key.stringValue = value.name;
                }
                bool remove = GUILayout.Button("−", GUILayout.Width(24));
                EditorGUILayout.EndHorizontal();
                if (remove) { list.DeleteArrayElementAtIndex(i); break; }
                var go = value as GameObject;
                if (!go && value is Component component) go = component.gameObject;
                if (go)
                {
                    var options = new List<Object> { go };
                    var labels = new List<string> { "GameObject" };
                    foreach (var c in go.GetComponents<Component>())
                    {
                        if (!c) continue;
                        options.Add(c);
                        labels.Add(options.Count - 1 + " · " + c.GetType().Name);
                    }
                    int current = options.IndexOf(value);
                    if (current >= 0)
                    {
                        int index = EditorGUILayout.Popup(current, labels.ToArray());
                        if (index != current) obj.objectReferenceValue = options[index];
                    }
                }
                if (string.IsNullOrWhiteSpace(key.stringValue) || !keys.Add(key.stringValue.Trim()))
                    EditorGUILayout.HelpBox("請填寫不重複的 Key", MessageType.Warning);
                if (!value) EditorGUILayout.HelpBox("尚未指定物件或引用已遺失", MessageType.Warning);
            }

            if (GUILayout.Button("+ 新增引用")) Add(list, null);
            var area = GUILayoutUtility.GetRect(0, 48, GUILayout.ExpandWidth(true));
            GUI.Box(area, "拖曳物件或素材到這裡，可一次加入多個");
            var e = Event.current;
            if (area.Contains(e.mousePosition) && (e.type == EventType.DragUpdated || e.type == EventType.DragPerform))
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    foreach (var obj in DragAndDrop.objectReferences)
                        if (obj && (scene || EditorUtility.IsPersistent(obj))) Add(list, obj);
                }
                e.Use();
            }
            serializedObject.ApplyModifiedProperties();
        }

        private static void Add(SerializedProperty list, Object obj)
        {
            int index = list.arraySize;
            list.arraySize++;
            var item = list.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("key").stringValue = obj ? obj.name : "";
            item.FindPropertyRelative("value").objectReferenceValue = obj;
        }
    }
}

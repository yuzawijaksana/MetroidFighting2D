// ============================================================
// GameStarterEditor — Custom inspector untuk GameStarter: menampilkan tabel
// binding device & data pemain secara live saat Play (hanya jalan di Editor).
// Dipakai/dihubungkan ke: GameStarter (target inspector) — field binding
// private diakses via reflection agar tanpa mengubah script inti.
// ============================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameStarter))]
public class GameStarterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var script = (GameStarter)target;

        // Tabel binding device (live saat Play)
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("=== Tabel Binding Device ===", EditorStyles.boldLabel);

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Masuk Play Mode untuk melihat data binding live.", MessageType.Info);
        }
        else
        {
            DrawBindingTable(script);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("=== Semua Field ===", EditorStyles.boldLabel);

        // Render field default lainnya seperti biasa
        serializedObject.Update();
        SerializedProperty iterator = serializedObject.GetIterator();
        iterator.NextVisible(true);
        while (iterator.NextVisible(false))
        {
            EditorGUILayout.PropertyField(iterator, true);
        }
        serializedObject.ApplyModifiedProperties();

        if (GUI.changed)
        {
            EditorUtility.SetDirty(script);
        }
    }

    private void DrawBindingTable(GameStarter script)
    {
        // Ambil field binding private via reflection
        var p1Field = typeof(GameStarter).GetField("player1BoundGamepadId",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var p2Field = typeof(GameStarter).GetField("player2BoundGamepadId",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        int p1Id = p1Field != null ? (int)p1Field.GetValue(script) : -1;
        int p2Id = p2Field != null ? (int)p2Field.GetValue(script) : -1;

        // Header tabel
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Pemain", EditorStyles.boldLabel, GUILayout.Width(60));
        EditorGUILayout.LabelField("Device", EditorStyles.boldLabel, GUILayout.Width(160));
        EditorGUILayout.LabelField("Gamepad ID", EditorStyles.boldLabel, GUILayout.Width(90));
        EditorGUILayout.LabelField("Prefab", EditorStyles.boldLabel, GUILayout.Width(160));
        EditorGUILayout.EndHorizontal();

        DrawRow("P1", p1Id, script.selectedPlayer1Prefab);
        DrawRow("P2", p2Id, script.selectedPlayer2Prefab);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(
            $"Status: P1 = {(p1Id >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard1)")}, " +
            $"P2 = {(p2Id >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard2)")}");
    }

    private void DrawRow(string player, int gamepadId, GameObject prefab)
    {
        string deviceName = "Keyboard";
        if (gamepadId >= 0)
        {
            deviceName = "Gamepad (tak dikenal)";
            foreach (var gp in UnityEngine.InputSystem.Gamepad.all)
            {
                if (gp.deviceId == gamepadId) { deviceName = gp.displayName; break; }
            }
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(player, GUILayout.Width(60));
        EditorGUILayout.LabelField(deviceName, GUILayout.Width(160));
        EditorGUILayout.LabelField(gamepadId >= 0 ? $"#{gamepadId}" : "-", GUILayout.Width(90));
        EditorGUILayout.LabelField(prefab != null ? prefab.name : "-", GUILayout.Width(160));
        EditorGUILayout.EndHorizontal();
    }
}
#endif

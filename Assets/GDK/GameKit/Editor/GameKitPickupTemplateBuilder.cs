#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Scene content of the Pickup template. Shared by the gateway builder and the Template Library scene builder.</summary>
    internal static class GameKitPickupTemplateBuilder
    {
        internal const int DefaultPickupCount = 1;

        internal static GameObject BuildContent(Sprite visual, AudioClip sound, GameObject effect, int count)
        {
            if (visual == null) throw new System.InvalidOperationException("Pickup visual Sprite is missing.");
            if (count != 1 && count != 3) throw new System.ArgumentException("Supported pickup counts are 1 and 3.");

            var root = new GameObject("GDK Pickup Demo");
            root.AddComponent<GameKitRuntime>();
            root.AddComponent<CurrencySystem>();
            root.AddComponent<AudioManager>();
            root.AddComponent<FeedbackManager>();

            var pickup = new GameObject("Pickup");
            pickup.transform.SetParent(root.transform, false);
            pickup.AddComponent<SpriteRenderer>().sprite = visual;

            var cameraObject = new GameObject("Demo Camera");
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.position = new Vector3(0, 0, -10);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(2, visual.bounds.extents.y * 2);
            cameraObject.AddComponent<AudioListener>();

            PickupDemo demo = root.AddComponent<PickupDemo>();
            demo.Configure(pickup, sound, effect);
            if (count == 3) ConfigureCrystalGoal(root, pickup, camera, demo);
            return root;
        }

        private static void ConfigureCrystalGoal(GameObject root, GameObject pickup, Camera camera, PickupDemo demo)
        {
            var crystals = new GameObject[3];
            crystals[0] = pickup;
            float spacing = Mathf.Max(1f, pickup.GetComponent<SpriteRenderer>().bounds.size.x * 1.4f);
            for (int i = 0; i < crystals.Length; i++)
            {
                if (i > 0) crystals[i] = Object.Instantiate(pickup, root.transform);
                crystals[i].name = "Crystal " + (i + 1);
                crystals[i].transform.localPosition = new Vector3((i - 1) * spacing, 0, 0);
            }
            camera.orthographicSize = Mathf.Max(camera.orthographicSize, spacing * 2.4f);

            var hud = new GameObject("Crystal HUD", typeof(RectTransform), typeof(Canvas));
            hud.transform.SetParent(root.transform, false);
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            TextMeshProUGUI label = CreateHudLabel(hud.transform, "Crystal amount", "0", new Vector2(.5f, .9f));
            CreateHudLabel(hud.transform, "Goal", "Crystals required: 3", new Vector2(.5f, .81f));

            var view = hud.AddComponent<CurrencyView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("currencyId").stringValue = PickupDemo.CurrencyId;
            serialized.FindProperty("amountLabel").objectReferenceValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject completed = CreateHudLabel(hud.transform, "Completion panel", "Level complete", new Vector2(.5f, .5f)).gameObject;
            completed.SetActive(false);
            demo.ConfigureCrystals(crystals, completed, camera);
        }

        private static TextMeshProUGUI CreateHudLabel(Transform parent, string name, string text, Vector2 anchor)
        {
            var host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);
            var label = host.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = 34;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(420, 52);
            rect.anchoredPosition = Vector2.zero;
            return label;
        }
    }
}
#endif

using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Gwent.Core
{
    // The system's clipboard. In a browser Unity's own is the game's alone, so the page is asked (Plugins/WebGL/
    // GwentPage.jslib): it may refuse or first ask the player, and then a small box of the browser's own holds the text to
    // copy, or takes the text to paste.
    public static class Clipboard
    {
        public static void Copy(string text, string prompt)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GwentCopy(text, prompt);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        // pasted: called with the text, at once or (in a browser) once the player has let the page read it
        public static void Paste(string prompt, Action<string> pasted)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GameObject go = new GameObject("ClipboardAnswer" + ++asked); // the page answers it by its name
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Answer>().pasted = pasted;
            GwentPaste(go.name, prompt);
#else
            pasted(GUIUtility.systemCopyBuffer ?? "");
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private static int asked;

        [DllImport("__Internal")]
        private static extern void GwentCopy(string text, string prompt);

        [DllImport("__Internal")]
        private static extern void GwentPaste(string receiver, string prompt);

        private class Answer : MonoBehaviour
        {
            public Action<string> pasted;

            // From the page, by its name
            [UnityEngine.Scripting.Preserve]
            public void OnPasted(string text)
            {
                Destroy(gameObject);
                pasted(text);
            }
        }
#endif
    }
}

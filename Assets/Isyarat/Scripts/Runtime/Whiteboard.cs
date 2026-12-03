using UnityEngine;
using UnityEngine.UI;

namespace Isyarat
{
    /// <summary>The whiteboard beside Dr. Lintang: shows the English word of the current sign and the lesson status.</summary>
    public class Whiteboard : MonoBehaviour
    {
        public Text wordText;
        public Text howToText;
        public Text statusText;
        public Text footerText;

        public void Show(string word, string howTo, string status, string footer)
        {
            if (wordText) wordText.text = word;
            if (howToText) howToText.text = howTo;
            if (statusText) statusText.text = status;
            if (footerText) footerText.text = footer;
        }

        public void SetStatus(string status) { if (statusText) statusText.text = status; }
        public void SetWord(string word) { if (wordText) wordText.text = word; }
        public void SetHowTo(string how) { if (howToText) howToText.text = how; }
        public void SetFooter(string footer) { if (footerText) footerText.text = footer; }
    }
}

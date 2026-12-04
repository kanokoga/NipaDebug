using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NipaDebugs
{
    [RequireComponent(typeof(VerticalLayoutGroup))]
    [RequireComponent(typeof(ContentSizeFitter))]
    public class TextWithBgUI : MonoBehaviour
    {
        public RectTransform BackgroundRect => this.rectTransform;
        public Image BackgroundImage => this.backgroundImage;
        public TMP_Text TextComponent => this.textComp;

        [SerializeField] private int padding = 5;
        private RectTransform rectTransform;
        private Image backgroundImage;
        private TMP_Text textComp;
        private LayoutElement textLayout;


        public void SetText(string text)
        {
            this.gameObject.SetActive(text.Length > 0);
            this.textComp.text = text;
        }

        internal bool SetMaxWidth(int maxWidth)
        {
            var textMaxWidth = Mathf.Max(1f, maxWidth - this.padding * 2f);
            if(this.textLayout.maxWidth == textMaxWidth)
            {
                return false;
            }

            this.textLayout.maxWidth = textMaxWidth;
            return true;
        }

        private void Awake()
        {
            this.textComp = this.GetComponentInChildren<TMP_Text>();
            if(this.textComp.TryGetComponent(out this.textLayout) == false)
            {
                this.textLayout = this.textComp.gameObject.AddComponent<LayoutElement>();
            }

            this.rectTransform = this.GetComponent<RectTransform>();
            this.backgroundImage = this.GetComponentInChildren<Image>();
            var verticalLayoutGroup = this.GetComponent<VerticalLayoutGroup>();
            verticalLayoutGroup.childControlHeight = true;
            verticalLayoutGroup.childControlWidth = true;
            verticalLayoutGroup.childForceExpandHeight = false;
            verticalLayoutGroup.childForceExpandWidth = false;
            verticalLayoutGroup.padding = new RectOffset(
                this.padding,
                this.padding,
                this.padding,
                this.padding);
            var contentSizeFitter = this.GetComponent<ContentSizeFitter>();
            contentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}

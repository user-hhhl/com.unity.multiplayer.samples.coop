using System;
using TMPro;
using UnityEngine;

namespace Unity.BossRoom.Gameplay.UI
{
    public class QualityButton : MonoBehaviour
    {
        [SerializeField]
        TMP_Text m_QualityBtnText;

        private void Start()
        {
            var index = QualitySettings.GetQualityLevel();
            m_QualityBtnText.text = LocalizeQualityName(QualitySettings.names[index]);
        }

        public void SetQualitySettings()
        {
            var qualityLevels = QualitySettings.names.Length - 1;
            var currentLevel = QualitySettings.GetQualityLevel();

            if (currentLevel < qualityLevels)
            {
                QualitySettings.IncreaseLevel();
                m_QualityBtnText.text = LocalizeQualityName(QualitySettings.names[QualitySettings.GetQualityLevel()]);
            }
            else
            {
                QualitySettings.SetQualityLevel(0);
                m_QualityBtnText.text = LocalizeQualityName(QualitySettings.names[QualitySettings.GetQualityLevel()]);
            }
        }

        // 画质档位名称来自 ProjectSettings/QualitySettings.asset，界面显示时转成中文
        static string LocalizeQualityName(string qualityName)
        {
            switch (qualityName)
            {
                case "Low": return "低";
                case "Medium": return "中";
                case "High": return "高";
                case "Ultra": return "极高";
                default: return qualityName;
            }
        }
    }
}



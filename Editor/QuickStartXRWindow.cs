using UnityEditor;
using UnityEngine;

namespace QuickStartXR.Editor
{
    public class QuickStartXRWindow : EditorWindow
    {
        private Vector2 _scroll;
        private QuickStartXRValidation.Report _lastReport;
        private bool _isBusy;
        private string _busyMessage;

        [MenuItem("Tools/QuickStartXR")]
        public static void Open()
        {
            QuickStartXRWindow window = GetWindow<QuickStartXRWindow>("QuickStartXR");
            window.minSize = new Vector2(520, 420);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshReport();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("QuickStartXR", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Automates Android OpenXR setup for Meta Quest style Unity projects. Supports Unity 2022.3+ and blocks HDRP.",
                MessageType.Info);

            DrawStatus();
            DrawUnityInitialisation();
            DrawPassthroughCameraApi();
            DrawValidation();

            EditorGUILayout.EndScrollView();
        }

        private void DrawStatus()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Project Status", EditorStyles.boldLabel);

            if (_lastReport == null)
            {
                RefreshReport();
            }

            if (_lastReport != null)
            {
                for (int i = 0; i < _lastReport.Items.Count; i++)
                {
                    QuickStartXRValidation.Item item = _lastReport.Items[i];
                    MessageType type = MessageType.Info;
                    if (item.IsError)
                    {
                        type = MessageType.Error;
                    }
                    else if (item.IsWarning)
                    {
                        type = MessageType.Warning;
                    }

                    string message = item.Message;
                    if (item.AutoFixable)
                    {
                        message += "\nAuto-fixable by UnityInitialisation/fixErrors.";
                    }

                    EditorGUILayout.HelpBox(message, type);
                }
            }

            if (GUILayout.Button("Refresh Status"))
            {
                RefreshReport();
            }
        }

        private void DrawUnityInitialisation()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("UnityInitialisation", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(_isBusy);
            if (GUILayout.Button("Convert Current Project To Android OpenXR VR", GUILayout.Height(34)))
            {
                RunUnityInitialisation();
            }
            EditorGUI.EndDisabledGroup();
        }

        private void DrawPassthroughCameraApi()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("PassthroughCameraApi", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(_isBusy);
            if (GUILayout.Button("Import Passthrough Camera API Samples", GUILayout.Height(34)))
            {
                RunPassthroughImport();
            }
            EditorGUI.EndDisabledGroup();
        }

        private void DrawValidation()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(_isBusy);
            if (GUILayout.Button("fixErrors", GUILayout.Height(30)))
            {
                RunFixErrors();
            }
            EditorGUI.EndDisabledGroup();

            if (_isBusy)
            {
                EditorGUILayout.HelpBox(_busyMessage, MessageType.None);
            }
        }

        private void RefreshReport()
        {
            _lastReport = QuickStartXRValidation.Validate();
            Repaint();
        }

        private async void RunUnityInitialisation()
        {
            _isBusy = true;
            _busyMessage = "Running UnityInitialisation...";
            Repaint();

            try
            {
                await QuickStartXRProjectSetup.RunInitialisationAsync();
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("QuickStartXR Error", ex.Message, "OK");
            }
            finally
            {
                _isBusy = false;
                _busyMessage = string.Empty;
                RefreshReport();
                Repaint();
            }
        }

        private async void RunPassthroughImport()
        {
            _isBusy = true;
            _busyMessage = "Importing Passthrough Camera API samples...";
            Repaint();

            try
            {
                await QuickStartXRPassthroughImporter.ImportAsync();
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("QuickStartXR Error", ex.Message, "OK");
            }
            finally
            {
                _isBusy = false;
                _busyMessage = string.Empty;
                RefreshReport();
                Repaint();
            }
        }

        private async void RunFixErrors()
        {
            _isBusy = true;
            _busyMessage = "Fixing valid auto-fixable errors...";
            Repaint();

            try
            {
                await QuickStartXRProjectSetup.FixErrorsAsync();
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("QuickStartXR Error", ex.Message, "OK");
            }
            finally
            {
                _isBusy = false;
                _busyMessage = string.Empty;
                RefreshReport();
                Repaint();
            }
        }
    }
}

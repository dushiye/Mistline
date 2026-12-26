using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Mistline.Editor
{
    /// <summary>Lightweight route study in Scene view. The renderer and generated meshes only exist in Play mode.</summary>
    [CustomEditor(typeof(MistlineGame))]
    public sealed class StageInspector : UnityEditor.Editor
    {
        const string Path = "Assets/Mistline/Scenes/RainPass.unity";
        const string Checked = "Mistline.firstScene.v1";
        static Stage stage;
        static Vector3[] road, left, right;
        static Bounds extent;
        static readonly Color amber=new Color(1f,.592f,.097f);
        static readonly Color white=new Color(.9f,.977f,.978f);
        int index;
        [InitializeOnLoadMethod]
        static void Ready()
        {
            if(Application.isBatchMode||SessionState.GetBool(Checked,false))return;
            EditorApplication.delayCall+=FirstScene;
        }
        static void FirstScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Path))return;
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)
            {
                EditorApplication.delayCall+=FirstScene;
                return;
            }
            SessionState.SetBool(Checked,true);
            var scene=SceneManager.GetActiveScene();
            if(scene.isDirty||SceneManager.sceneCount!=1)return;
            // On a new checkout with no scene history Unity opens its default untitled scene.
            if(string.IsNullOrEmpty(scene.path)&&scene.rootCount<=2)
                scene=EditorSceneManager.OpenScene(Path,OpenSceneMode.Single);
            if(scene.path!=Path)return;
            foreach(var root in scene.GetRootGameObjects())
                if(root.GetComponent<MistlineGame>())Selection.activeGameObject=root;
            EditorApplication.delayCall+=Fit;
        }
        static bool Load()
        {
            if(stage!=null)return true;
            var data=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Mistline/Resources/Stage/route.csv");
            var gates=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Mistline/Resources/Stage/gates.txt");
            var notes=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Mistline/Resources/Stage/turns.csv");
            if(!data||!gates||!notes)return false;
            stage=Stage.Parse(data.text,gates.text,notes.text);
            int n=Mathf.CeilToInt(stage.Length/4)+1;
            road=new Vector3[n];left=new Vector3[n];right=new Vector3[n];
            extent=new Bounds(stage.At(0).pos,Vector3.zero);
            for(int i=0;i<n;i++)
            {
                var pt=stage.At(stage.Length*i/(n-1));
                road[i]=pt.pos;left[i]=pt.Offset(-pt.halfWidth);right[i]=pt.Offset(pt.halfWidth);
                extent.Encapsulate(pt.pos);
            }
            return true;
        }
        [MenuItem("Mistline/Frame Route in Scene View")]
        public static void Fit()
        {
            if(!Load()||SceneManager.GetActiveScene().path!=Path)return;
            var scene=SceneView.lastActiveSceneView;
            if(!scene)return;
            scene.LookAt(extent.center,Quaternion.Euler(62,0,0),extent.extents.magnitude*1.14f,true);
            scene.Repaint();
        }
        [DrawGizmo(GizmoType.Selected|GizmoType.NonSelected)]
        static void Survey(MistlineGame game,GizmoType kind)
        {
            if(EditorApplication.isPlaying || !SceneView.currentDrawingSceneView || Event.current==null ||
               Event.current.type!=EventType.Repaint||!Load())return;
            using(new Handles.DrawingScope(new Color(.17f,.25f,.27f,.74f)))
            {
                Handles.DrawAAPolyLine(8,road);
                Handles.DrawAAPolyLine(1.5f,left);Handles.DrawAAPolyLine(1.5f,right);
            }
            using(new Handles.DrawingScope(amber))
            {
                Handles.DrawAAPolyLine(3,road);
                foreach(var turn in stage.Turns)if(turn.hairpin)
                {
                    var p=stage.At(turn.apex);
                    Handles.DrawWireDisc(p.pos,p.up,9);
                }
            }
            using(new Handles.DrawingScope(white))
            {
                for(int i=-1;i<stage.Gates.Length;i++)
                {
                    var pt=stage.At(i<0?0f:stage.Gates[i]);
                    var tip=pt.pos+Vector3.up*24;
                    Handles.DrawLine(pt.pos,tip);
                    Handles.DrawLine(pt.Offset(-pt.halfWidth),pt.Offset(pt.halfWidth));
                    Handles.Label(tip,i<0?"START":i+1==stage.Gates.Length?"FINISH":"CP "+(i+1).ToString("D2"));
                }
            }
        }
        public override void OnInspectorGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("MISTLINE     /     STAGE 07",EditorStyles.boldLabel);
            if(!Load())return;
            EditorGUILayout.LabelField($"{stage.Length/1000:F3} km     +264 m     {stage.Turns.Length} bends     {stage.Gates.Length} splits");
            EditorGUILayout.Space();
            if(Application.isPlaying)
            {
                var game=(MistlineGame)target;
                EditorGUILayout.LabelField(game.Phase.ToString());
                if(game.Car!=null)EditorGUILayout.LabelField($"{game.DisplayDistance:F1} m    {game.DisplaySpeed*3.6f:F1} km/h");
                if(GUILayout.Button("Stop"))EditorApplication.isPlaying=false;
                return;
            }
            EditorGUILayout.HelpBox("场景视图显示路线和计时点。按 Play 加载山林、车辆、雨景和声音。\nEnter 计时     F 跟拍     Tab 沿途观景",MessageType.Info);
            if(GUILayout.Button("Play Rain Pass",GUILayout.Height(34)))EditorApplication.isPlaying=true;
            if(GUILayout.Button("Frame entire pass"))Fit();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Viewpoints",EditorStyles.boldLabel);
            var sites=Lookouts.Places;
            string[] names=new string[sites.Length];
            for(int i=0;i<names.Length;i++)names[i]=$"{i+1:D2}   {sites[i].name}     {sites[i].station/1000:F3} km";
            index=EditorGUILayout.Popup(index,names);
            if(GUILayout.Button("Frame selected section"))
            {
                var v=SceneView.lastActiveSceneView;
                if(v)v.LookAt(stage.At(sites[index].station).pos,Quaternion.Euler(60,0,0),90f,false);
            }
        }
    }
}

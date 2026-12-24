using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Compilation;
using A=UnityEditor.AssetDatabase;

[InitializeOnLoad]
static class PenroseSortOnce {
 const string R="PenroseAudit/";
 static string[][] Rows()=>File.ReadAllLines(R+"plan.tsv").Select(l=>l.Split('\t')).ToArray();
 static void State(string s)=>File.WriteAllText(R+"state.txt",s);
 static string Read()=>File.Exists(R+"state.txt")?File.ReadAllText(R+"state.txt"):"";
 static PenroseSortOnce(){ EditorApplication.update+=Tick; }
 static void Check(bool ok,string error){if(!ok)throw new Exception(error);}
 static string Hash(string p){
  using(var f=File.OpenRead(p))using(var h=SHA256.Create())
   return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
 }
 static void Verify(string[] row,int i){
  string p=row[i];
  Check(A.GUIDToAssetPath(row[2])==p && Hash(p)==row[3] && Hash(p+".meta")==row[4],p);
 }
 static void Folder(string p){
  if(A.IsValidFolder(p))return;
  int i=p.LastIndexOf('/');
  string parent=p.Substring(0,i);
  Folder(parent);
  Check(!Directory.Exists(p)&&!File.Exists(p+".meta")&&A.GUIDToAssetPath(A.CreateFolder(parent,p.Substring(i+1)))==p,p);
  File.AppendAllText(R+"folders.txt",p+"\n");
 }
 static void Snapshot(string label){
  var lines=A.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/")&&!A.IsValidFolder(p))
   .Select(p=>A.AssetPathToGUID(p)+" "+string.Join(",",A.GetDependencies(p,false).Select(x=>A.AssetPathToGUID(x)).OrderBy(x=>x))).OrderBy(x=>x).ToArray();
  File.WriteAllLines(R+label+".deps",lines);
  File.WriteAllLines(R+label+".missing",File.ReadAllLines(R+"refs.txt").Where(g=>string.IsNullOrEmpty(A.GUIDToAssetPath(g))));
  Check(!EditorUtility.scriptCompilationFailed,"compile failed");
 }
 static void Move(string a,string b,string guid){
  Check(!File.Exists(b)&&!File.Exists(b+".meta")&&A.GUIDToAssetPath(guid)==a,a);
  string e=A.MoveAsset(a,b);
  Check(string.IsNullOrEmpty(e),e);
  File.AppendAllText(R+"manifest.tsv",a+"\t"+b+"\t"+guid+"\n");
 }
 static void UndoMoves(){
  State("rolling back");
  A.StartAssetEditing();
  try{foreach(var r in Rows().Reverse())if(A.GUIDToAssetPath(r[2])==r[1])Move(r[1],r[0],r[2]);}
  finally{A.StopAssetEditing();}
  State("reverted");
 }
 static void Tick(){
  if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
  string s=Read();
  if(s=="waiting")return;
  EditorApplication.update-=Tick;
  try{
   if(s=="undo"){UndoMoves();return;}
   if(s=="validate"){
    foreach(var r in Rows())Verify(r,1);
    Snapshot("after");
    foreach(string ext in new[]{".deps",".missing"})Check(File.ReadAllText(R+"before"+ext)==File.ReadAllText(R+"after"+ext),ext);
    State("passed");
    EditorApplication.update+=Tick;
    return;
   }
   if(s=="passed"){EditorApplication.update+=Tick;return;}
   if(s!="run"||DateTime.UtcNow-File.GetLastWriteTimeUtc(R+"state.txt")>TimeSpan.FromMinutes(5))return;
   State("preflight");
   for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
    Check(!UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty,"dirty scene");
   Check(!Lightmapping.isRunning && !EditorUtility.scriptCompilationFailed,"busy or compile failed");
   var rows=Rows();
   foreach(var r in rows)Verify(r,0);
   Snapshot("before");
   foreach(var r in rows)Folder(r[1].Substring(0,r[1].LastIndexOf('/')));
   foreach(var r in rows){
    string e=A.ValidateMoveAsset(r[0],r[1]);Check(string.IsNullOrEmpty(e),e);
   }
   State("moving");
   A.StartAssetEditing();
   try{foreach(var r in rows)Move(r[0],r[1],r[2]);}
   finally{A.StopAssetEditing();}
   State("validate");
   CompilationPipeline.RequestScriptCompilation();
   EditorApplication.update+=Tick;
  }catch(Exception e){
   File.AppendAllText(R+"failure.txt",e.ToString()+"\n");
   if(Read()=="moving"||Read()=="validate")UndoMoves();else State("halted");
  }
 }
}

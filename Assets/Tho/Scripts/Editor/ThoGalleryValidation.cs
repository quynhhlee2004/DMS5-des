#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DMS5.Tho.Editor
{
    public static class ThoGalleryValidation
    {
        [MenuItem("Tools/Thọ/Validate five-photo gallery")]
        public static void Validate()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Tho/Scenes/Tho_PoseGame.unity");
            ThoPhotoCapture module=null;
            foreach(var root in scene.GetRootGameObjects())
                if((module=root.GetComponentInChildren<ThoPhotoCapture>(true))!=null)break;
            if(module==null)throw new Exception("Photo module missing");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var type=typeof(ThoPhotoCapture);
            module.ResetSession();
            module.ConfigureSession(true);
            string session="validation_"+Guid.NewGuid().ToString("N");
            type.GetField("sessionId",flags).SetValue(module,session);
            string folder=Path.Combine(Application.persistentDataPath,"ThoPhotos",session);
            Directory.CreateDirectory(folder);
            var list=(IList)type.GetField("photos",flags).GetValue(module);
            var itemType=list.GetType().GetGenericArguments()[0];
            try
            {
                for(int round=1;round<=5;round++)
                {
                    var image=new Texture2D(32,24,TextureFormat.RGBA32,false);
                    var pixels=new Color32[32*24];
                    for(int i=0;i<pixels.Length;i++)
                        pixels[i]=new Color32((byte)(round*35),(byte)(i%32*7),95,255);
                    image.SetPixels32(pixels);image.Apply(false,false);
                    string path=Path.Combine(folder,$"round_{round:00}.png");
                    File.WriteAllBytes(path,image.EncodeToPNG());
                    object item=Activator.CreateInstance(itemType);
                    itemType.GetField("round").SetValue(item,round);
                    itemType.GetField("path").SetValue(item,path);
                    itemType.GetField("texture").SetValue(item,image);
                    list.Add(item);
                }
                module.ShowGallery("Validation draw");
                WaitForGif(module,type,flags);
                if(module.Count!=5)throw new Exception("Five gallery photos missing");
                string gif=(string)type.GetField("gifPath",flags).GetValue(module);
                if(gif==null || !File.Exists(gif))throw new Exception("Gallery GIF missing");
                type.GetMethod("PublishQr",flags).Invoke(module,null);
                string url=(string)type.GetField("sessionUrl",flags).GetValue(module);
                var qr=new UnityEditor.SerializedObject(module).FindProperty("qrImage")
                    .objectReferenceValue as UnityEngine.UI.RawImage;
                if(string.IsNullOrEmpty(url) || url.Contains("127.0.0.1") ||
                    qr==null || !qr.gameObject.activeSelf || qr.texture==null)
                    throw new Exception("Private QR failed to replace loading area");
                module.DeleteSelectedPhoto();
                WaitForGif(module,type,flags);
                if(module.Count!=4 || File.Exists(Path.Combine(folder,"round_01.png")))
                    throw new Exception("Photo deletion or GIF regeneration failed");
                module.ResetSession();
                if(module.Count!=0 || !File.Exists(Path.Combine(folder,"round_02.png")))
                    throw new Exception("Restart cleanup erased previous saved session");
                var request=(HttpWebRequest)WebRequest.Create(url);
                request.Timeout=4000;request.Proxy=null;
                using(var response=(HttpWebResponse)request.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream()))
                    if(!reader.ReadToEnd().Contains("round_02.png"))
                        throw new Exception("Restart invalidated the previous QR link");
                module.ShowGallery("No-photo validation");
                if(!module.gameObject.activeInHierarchy || qr.gameObject.activeSelf ||
                    type.GetField("sessionUrl",flags).GetValue(module)!=null)
                    throw new Exception("No-photo session displayed a QR");
                Debug.Log("[Thọ] Five-photo gallery, async GIF, automatic QR texture, deletion/regeneration, no-photo screen and previous QR retention passed.");
            }
            finally
            {
                if(Directory.Exists(folder))Directory.Delete(folder,true);
            }
        }
        private static void WaitForGif(ThoPhotoCapture module,Type type,BindingFlags flags)
        {
            var update=type.GetMethod("Update",flags);
            var field=type.GetField("gifTask",flags);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(clock.ElapsedMilliseconds<5000)
            {
                var task=field.GetValue(module) as Task;
                if(task==null)break;
                if(task.IsCompleted)update.Invoke(module,null);
                else Thread.Sleep(20);
            }
            if(field.GetValue(module)!=null)throw new Exception("GIF did not finish asynchronously");
        }
    }
}
#endif

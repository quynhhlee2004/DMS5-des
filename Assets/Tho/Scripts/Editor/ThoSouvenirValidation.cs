#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using QRCoder;
using UnityEditor;
using UnityEngine;

namespace DMS5.Tho.Editor
{
    public static class ThoSouvenirValidation
    {
        private sealed class TimeoutClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                var request=base.GetWebRequest(address);
                request.Timeout=4000;
                if(request is HttpWebRequest http)http.ReadWriteTimeout=4000;
                return request;
            }
        }
        [MenuItem("Tools/Thọ/Validate souvenir GIF and local downloads")]
        public static void Validate()
        {
            string inputFolder=Path.Combine(Path.GetTempPath(),"Tho-gif-input-validation");
            Directory.CreateDirectory(inputFolder);
            var paths=new string[3];
            for(int i=0;i<paths.Length;i++)
            {
                var frame=new Texture2D(16,16,TextureFormat.RGBA32,false);
                var pixels=new Color32[16*16];
                for(int j=0;j<pixels.Length;j++)
                    pixels[j]=new Color32((byte)(i*80+j%16),(byte)(j/16*12),(byte)(255-i*70),255);
                frame.SetPixels32(pixels);frame.Apply(false,false);
                paths[i]=Path.Combine(inputFolder,$"frame_{i}.png");
                File.WriteAllBytes(paths[i],frame.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frame);
            }
            byte[] gif=ThoGifEncoder.EncodePngFiles(paths,16,70).bytes;
            Directory.Delete(inputFolder,true);
            if(gif.Length<100 || System.Text.Encoding.ASCII.GetString(gif,0,6)!="GIF89a" ||
                gif.Count(b=>b==0x2C)<3)throw new Exception("Animated GIF structure failed");
            string sample=Path.Combine(Path.GetTempPath(),"Tho-souvenir-validation.gif");
            File.WriteAllBytes(sample,gif);
            using(var qr=new QRCodeGenerator())
            using(var data=qr.CreateQrCode("http://192.0.2.1:8765/s/example",QRCodeGenerator.ECCLevel.Q))
                if(data.ModuleMatrix.Count<21)throw new Exception("QR generation failed");
            string folder=Path.Combine(Path.GetTempPath(),"Tho-souvenir-server-validation");
            Directory.CreateDirectory(folder);
            string first=Path.Combine(folder,"round_01.png");
            string second=Path.Combine(folder,"round_02.png");
            string animation=Path.Combine(folder,"souvenir.gif");
            File.WriteAllBytes(first,new byte[]{1,2,3});
            File.WriteAllBytes(second,new byte[]{4,5,6});
            File.WriteAllBytes(animation,gif);
            using(var server=new ThoSouvenirServer(18765))
            {
                if(server.Start(out string error))
                {
                    string token=ThoSouvenirServer.NewToken();
                    string other=ThoSouvenirServer.NewToken();
                    string url=server.Register(token,folder,new[]{first,second},animation,TimeSpan.FromMinutes(30));
                    server.Register(other,folder,new[]{second},null,TimeSpan.FromMinutes(30));
                    using(var client=new TimeoutClient())
                    {
                        client.Proxy=null;
                        string page=client.DownloadString(url);
                        if(!page.Contains("round_01.png") || !page.Contains("souvenir.gif"))
                            throw new Exception("Session page missing media links");
                        byte[] photo=client.DownloadData(url+"/round_01.png");
                        if(photo.Length!=3 || photo[0]!=1)throw new Exception("PNG download failed");
                        byte[] zip=client.DownloadData(url+"/all.zip");
                        using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read))
                            if(archive.Entries.Count!=3)throw new Exception("ZIP missing media");
                        try { client.DownloadData(server.Address+"/s/"+other+"/round_01.png");
                            throw new Exception("Session isolation failed"); }
                        catch(WebException web) when((web.Response as HttpWebResponse)?.StatusCode==HttpStatusCode.NotFound){}
                        server.Update(token,new[]{second},null);
                        string updated=client.DownloadString(url);
                        if(updated.Contains("round_01.png") || updated.Contains("souvenir.gif"))
                            throw new Exception("Deleted media remained on download page");
                        try { client.DownloadData(url+"/round_01.png");
                            throw new Exception("Deleted photo remained downloadable"); }
                        catch(WebException web) when((web.Response as HttpWebResponse)?.StatusCode==HttpStatusCode.NotFound){}
                        server.Register(token,folder,new[]{first},null,TimeSpan.FromSeconds(-1));
                        try { client.DownloadString(url);throw new Exception("Expired session remained accessible"); }
                        catch(WebException web) when((web.Response as HttpWebResponse)?.StatusCode==HttpStatusCode.NotFound){}
                    }
                    server.Revoke(other);
                    string deleteFolder=folder+"-delete";
                    Directory.CreateDirectory(deleteFolder);
                    File.WriteAllBytes(Path.Combine(deleteFolder,"round_01.png"),new byte[]{9});
                    string deleteToken=ThoSouvenirServer.NewToken();
                    server.Register(deleteToken,deleteFolder,
                        new[]{Path.Combine(deleteFolder,"round_01.png")},null,TimeSpan.FromMinutes(30));
                    server.Delete(deleteToken);
                    if(Directory.Exists(deleteFolder))throw new Exception("Explicit session deletion failed");
                    Debug.Log("[Thọ] Local server page, PNG, GIF link, ZIP, isolation, media removal, expiry and deletion passed.");
                }
                else Debug.LogWarning("[Thọ] Local server network test unavailable: "+error);
            }
            Directory.Delete(folder,true);
            Debug.Log("[Thọ] GIF bytes and QR matrix generated. Sample: "+sample);
        }
    }
}
#endif

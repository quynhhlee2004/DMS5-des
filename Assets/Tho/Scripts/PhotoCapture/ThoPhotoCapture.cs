using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Mediapipe.Unity;
using Mediapipe.Unity.Sample;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DMS5.Tho
{
    /// <summary>Session-choice gated, local-only snapshots from the existing webcam texture.</summary>
    public sealed class ThoPhotoCapture : MonoBehaviour
    {
        [Header("Existing camera")]
        [SerializeField] private RawImage mediaPipeScreenImage;
        [Header("Gallery")]
        [SerializeField] private bool showGalleryAtGameOver = true;
        [SerializeField] private GameObject galleryPanel;
        [SerializeField] private TMP_Text galleryTitleText;
        [SerializeField] private TMP_Text galleryScoreText;
        [SerializeField] private RectTransform galleryThumbnails;
        [SerializeField] private RawImage selectedPhotoImage;
        [SerializeField] private AspectRatioFitter selectedPhotoAspect;
        [SerializeField] private TMP_Text galleryStatusText;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button galleryRestartButton;
        [SerializeField] private ThoPoseGameManager gameManager;
        [Header("Animated souvenir")]
        [SerializeField] private RawImage gifPreviewImage;
        [SerializeField] private GameObject gifPreviewLabel;
        [SerializeField] private AspectRatioFitter gifPreviewAspect;
        [SerializeField] private TMP_Text gifStatusText;
        [SerializeField] private Button saveGifButton;
        [SerializeField, Range(160,1920)] private int gifWidth=960;
        [SerializeField, Range(0f,1f)] private float gifDitherStrength=0.45f;
        [Header("Local network downloads")]
        [SerializeField] private RawImage qrImage;
        [SerializeField] private GameObject qrPrompt;
        [SerializeField] private TMP_Text qrStatusText;
        [SerializeField] private Button deleteSessionButton;
        [SerializeField, Range(1024,65535)] private int downloadPort=8765;
        [SerializeField, Min(1)] private int sessionExpirationMinutes=30;

        private sealed class Photo
        {
            public int round;
            public string path;
            public Texture2D texture;
        }
        private readonly List<Photo> photos = new List<Photo>();
        private readonly HashSet<int> capturedRounds = new HashSet<int>();
        private string sessionId;
        private int selectedIndex;
        private Task<ThoGifEncoder.Result> gifTask;
        private readonly List<Texture2D> gifPreviewFrames=new List<Texture2D>();
        private string gifPath,sessionToken,sessionUrl;
        private ThoSouvenirServer server;
        private Texture2D qrTexture;
        private float nextGifFrame;
        private int gifPreviewIndex;
        private bool photoEnabled;

        public int Count => photos.Count;
        public bool PhotoEnabled => photoEnabled;

        private void Awake()
        {
            previousButton?.onClick.AddListener(() => SelectPhoto(selectedIndex - 1));
            nextButton?.onClick.AddListener(() => SelectPhoto(selectedIndex + 1));
            saveButton?.onClick.AddListener(SaveSelectedPhoto);
            deleteButton?.onClick.AddListener(DeleteSelectedPhoto);
            galleryRestartButton?.onClick.AddListener(() => gameManager?.RestartGame());
            saveGifButton?.onClick.AddListener(SaveGif);
            deleteSessionButton?.onClick.AddListener(DeleteCurrentSession);
            ResetSession();
        }

        public void ConfigureSession(bool enablePhotos) => photoEnabled=enablePhotos;

        public bool CanCapture(bool solo,int soloPlayer=1)
        {
            return photoEnabled &&
                ImageSourceProvider.ImageSource is WebCamSource source && source.isPlaying &&
                source.GetCurrentTexture() is WebCamTexture;
        }

        public bool CaptureRound(int round, bool solo,int soloPlayer=1)
        {
            if (capturedRounds.Contains(round) || !CanCapture(solo,soloPlayer)) return false;
            capturedRounds.Add(round);
            Texture2D image = null;
            try
            {
                // Raw webcam pixels are captured at the timer boundary. UI and skeleton
                // graphics are separate canvases, so none can appear in this image.
                image = CaptureCleanWebcamFrame();
                if (image != null)
                {
                    string folder = Path.Combine(Application.persistentDataPath,"ThoPhotos",sessionId);
                    Directory.CreateDirectory(folder);
                    string path = Path.Combine(folder,$"round_{round:00}.png");
                    File.WriteAllBytes(path,image.EncodeToPNG());
                    photos.Add(new Photo { round=round,path=path,texture=image });
                    Debug.Log($"[Thọ photo] Saved round {round} to {path}");
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Thọ photo] Capture failed: {exception}");
                if (image != null) Release(image);
            }
            return false;
        }

        private Texture2D CaptureCleanWebcamFrame()
        {
            // WebCamTexture pixels contain no UI, live skeleton, or MediaPipe annotation canvas.
            if (!(ImageSourceProvider.ImageSource?.GetCurrentTexture() is WebCamTexture webcam) ||
                webcam.width <= 16 || webcam.height <= 16) return null;
            Color32[] raw = webcam.GetPixels32();
            if (raw == null || raw.Length < webcam.width * webcam.height) return null;
            Rect uv = mediaPipeScreenImage != null ? mediaPipeScreenImage.uvRect : new Rect(0,0,1,1);
            int degrees = mediaPipeScreenImage != null ?
                Mathf.RoundToInt(mediaPipeScreenImage.rectTransform.localEulerAngles.z / 90f) * 90 % 360 : 0;
            bool quarterTurn = degrees == 90 || degrees == 270;
            int width = quarterTurn ? webcam.height : webcam.width;
            int height = quarterTurn ? webcam.width : webcam.height;
            var oriented = new Color32[width * height];
            for (int y=0;y<height;y++) for (int x=0;x<width;x++)
            {
                float u=(x+0.5f)/width, v=(y+0.5f)/height;
                float sourceU=u, sourceV=v;
                switch (degrees)
                {
                    case 90: sourceU=v; sourceV=1f-u; break;
                    case 180: sourceU=1f-u; sourceV=1f-v; break;
                    case 270: sourceU=1f-v; sourceV=u; break;
                }
                int sx=Mathf.Clamp(Mathf.FloorToInt((uv.x+sourceU*uv.width)*webcam.width),0,webcam.width-1);
                int sy=Mathf.Clamp(Mathf.FloorToInt((uv.y+sourceV*uv.height)*webcam.height),0,webcam.height-1);
                oriented[y*width+x]=raw[sy*webcam.width+sx];
            }
            var result = new Texture2D(width,height,TextureFormat.RGBA32,false);
            result.SetPixels32(oriented);
            result.Apply(false,false);
            return result;
        }

        private void Update()
        {
            if(galleryPanel != null && galleryPanel.activeSelf && gifPreviewFrames.Count>0 && gifPreviewImage != null &&
                Time.unscaledTime>=nextGifFrame)
            {
                gifPreviewIndex=(gifPreviewIndex+1)%gifPreviewFrames.Count;
                gifPreviewImage.texture=gifPreviewFrames[gifPreviewIndex];
                if(gifPreviewAspect!=null)gifPreviewAspect.aspectRatio=
                    (float)gifPreviewFrames[gifPreviewIndex].width/gifPreviewFrames[gifPreviewIndex].height;
                nextGifFrame=Time.unscaledTime+0.7f;
            }
            if(gifTask==null || !gifTask.IsCompleted)return;
            var completed=gifTask;gifTask=null;
            if(completed.IsFaulted)
            {
                if(gifStatusText!=null)gifStatusText.text="GIF generation failed";
                Debug.LogError($"[Thọ GIF] {completed.Exception}");
                return;
            }
            try
            {
                string folder=Path.Combine(Application.persistentDataPath,"ThoPhotos",sessionId);
                Directory.CreateDirectory(folder);
                gifPath=Path.Combine(folder,"souvenir.gif");
                File.WriteAllBytes(gifPath,completed.Result.bytes);
                SetGifPreview(completed.Result);
                if(gifStatusText!=null)gifStatusText.text=$"Animated GIF ready · {photos.Count} frames";
                if(saveGifButton!=null)saveGifButton.interactable=true;
                server?.Update(sessionToken,photos.Select(photo=>photo.path),gifPath);
            }
            catch(Exception exception){Debug.LogError($"[Thọ GIF] Save failed: {exception}");}
        }

        public void ResetSession()
        {
            if(gifTask!=null)
            {
                var pending=gifTask;
                string oldFolder=Path.Combine(Application.persistentDataPath,"ThoPhotos",sessionId);
                string oldToken=sessionToken;
                string[] oldPhotos=photos.Select(photo=>photo.path).ToArray();
                var oldServer=server;
                _=pending.ContinueWith(task=>
                {
                    if(!task.IsCompletedSuccessfully)return;
                    try
                    {
                        Directory.CreateDirectory(oldFolder);
                        string path=Path.Combine(oldFolder,"souvenir.gif");
                        File.WriteAllBytes(path,task.Result.bytes);
                        oldServer?.Update(oldToken,oldPhotos,path);
                    }
                    catch { }
                });
            }
            if (galleryPanel != null) galleryPanel.SetActive(false);
            photoEnabled=false;
            ClearGifPreview();
            foreach (var photo in photos) if (photo.texture != null) Release(photo.texture);
            photos.Clear(); capturedRounds.Clear(); selectedIndex=0;
            gifTask=null;gifPath=null;sessionToken=null;sessionUrl=null;
            if(qrTexture!=null){Release(qrTexture);qrTexture=null;}
            if(qrImage!=null){qrImage.texture=null;qrImage.gameObject.SetActive(false);}
            if(qrStatusText!=null)qrStatusText.text="";
            if(gifPreviewImage!=null)gifPreviewImage.texture=null;
            if (galleryThumbnails != null)
                foreach (Transform child in galleryThumbnails)
                    if (Application.isPlaying) Destroy(child.gameObject); else DestroyImmediate(child.gameObject);
            sessionId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            // Saved files remain local until a player explicitly deletes them.
        }

        public void ShowGallery(string result,bool solo=false,int soloPlayer=1)
        {
            if (!showGalleryAtGameOver || galleryPanel == null) return;
            string[] titleParts=result.Split(new[]{"  ·  "},2,StringSplitOptions.None);
            if (galleryTitleText != null) galleryTitleText.text = titleParts[0];
            if (galleryScoreText != null) galleryScoreText.text=titleParts.Length>1?titleParts[1]:"";
            galleryPanel.SetActive(true);
            RebuildThumbnails();
            SelectPhoto(0);
            bool hasPhotos=photoEnabled && photos.Count>0;
            if(selectedPhotoImage!=null)selectedPhotoImage.gameObject.SetActive(hasPhotos);
            if(gifPreviewImage!=null)gifPreviewImage.gameObject.SetActive(hasPhotos);
            if(gifPreviewLabel!=null)gifPreviewLabel.SetActive(hasPhotos);
            if(qrPrompt!=null)qrPrompt.SetActive(hasPhotos);
            if(qrImage!=null){qrImage.texture=null;qrImage.gameObject.SetActive(false);}
            if(previousButton!=null)previousButton.interactable=hasPhotos;
            if(nextButton!=null)nextButton.interactable=hasPhotos;
            if(saveButton!=null)saveButton.interactable=hasPhotos;
            if(deleteButton!=null)deleteButton.interactable=hasPhotos;
            if(deleteSessionButton!=null)deleteSessionButton.interactable=hasPhotos;
            if(saveGifButton!=null)saveGifButton.interactable=false;
            if(!hasPhotos)
            {
                if(galleryStatusText!=null)galleryStatusText.text=photoEnabled?
                    "No photos were captured":"Played without photos";
                if(gifStatusText!=null)gifStatusText.text="No souvenir GIF";
                if(qrStatusText!=null)qrStatusText.text="No QR for this session";
                return;
            }
            gifPreviewIndex=0;nextGifFrame=Time.unscaledTime+0.7f;
            if(gifPreviewImage!=null)gifPreviewImage.texture=photos[0].texture;
            if(gifPreviewAspect!=null)gifPreviewAspect.aspectRatio=
                (float)photos[0].texture.width/photos[0].texture.height;
            GenerateGif();
            if(gifPreviewImage!=null)gifPreviewImage.texture=photos[0].texture;
            if(qrStatusText!=null)qrStatusText.text="Preparing private QR…";
            if(Application.isPlaying)StartCoroutine(PublishQrNextFrame());
        }

        private IEnumerator PublishQrNextFrame()
        {
            yield return null;
            PublishQr();
        }

        private void RebuildThumbnails()
        {
            if (galleryThumbnails == null) return;
            foreach (Transform child in galleryThumbnails)
                if(Application.isPlaying)Destroy(child.gameObject);else DestroyImmediate(child.gameObject);
            for (int i=0;i<photos.Count;i++)
            {
                int index=i;
                var item=new GameObject($"Round {photos[i].round} photo",typeof(RectTransform),typeof(RawImage),typeof(Button));
                item.transform.SetParent(galleryThumbnails,false);
                var image=item.GetComponent<RawImage>();
                image.texture=photos[i].texture;
                image.color=Color.white;
                item.GetComponent<Button>().onClick.AddListener(() => SelectPhoto(index));
            }
        }

        private void SelectPhoto(int index)
        {
            if (photos.Count==0)
            {
                if (selectedPhotoImage != null) selectedPhotoImage.texture=null;
                if (galleryStatusText != null) galleryStatusText.text="No photos in this game";
                return;
            }
            selectedIndex=(index+photos.Count)%photos.Count;
            var photo=photos[selectedIndex];
            if (selectedPhotoImage != null) selectedPhotoImage.texture=photo.texture;
            if (selectedPhotoAspect != null) selectedPhotoAspect.aspectRatio=(float)photo.texture.width/photo.texture.height;
            if (galleryStatusText != null) galleryStatusText.text=$"Round {photo.round}  ·  {selectedIndex+1}/{photos.Count}";
        }

        private void GenerateGif()
        {
            ClearGifPreview();
            if(gifPath!=null && File.Exists(gifPath))File.Delete(gifPath);
            gifPath=null;
            server?.Update(sessionToken,photos.Select(photo=>photo.path),null);
            if(photos.Count==0)
            {
                if(gifStatusText!=null)gifStatusText.text="No photos for GIF";
                if(gifPreviewImage!=null)gifPreviewImage.texture=null;
                server?.Revoke(sessionToken);
                if(qrImage!=null){qrImage.texture=null;qrImage.gameObject.SetActive(false);}
                if(qrStatusText!=null)qrStatusText.text="No photos available to download";
                gifTask=null;
                return;
            }
            string[] paths=photos.Select(photo=>photo.path).ToArray();
            int width=gifWidth;
            float dither=gifDitherStrength;
            if(gifStatusText!=null)gifStatusText.text="Creating animated GIF…";
            gifTask=Task.Run(()=>ThoGifEncoder.EncodePngFiles(paths,width,70,dither));
        }

        private void SetGifPreview(ThoGifEncoder.Result result)
        {
            ClearGifPreview();
            foreach(byte[] rgb in result.previewRgb)
            {
                var pixels=new Color32[result.width*result.height];
                for(int y=0;y<result.height;y++)for(int x=0;x<result.width;x++)
                {
                    int source=(y*result.width+x)*3;
                    pixels[(result.height-1-y)*result.width+x]=new Color32(
                        rgb[source],rgb[source+1],rgb[source+2],255);
                }
                var frame=new Texture2D(result.width,result.height,TextureFormat.RGB24,false);
                frame.SetPixels32(pixels);
                frame.Apply(false,true);
                gifPreviewFrames.Add(frame);
            }
            gifPreviewIndex=0;
            nextGifFrame=Time.unscaledTime+0.7f;
            if(gifPreviewImage!=null)gifPreviewImage.texture=gifPreviewFrames[0];
            if(gifPreviewAspect!=null)gifPreviewAspect.aspectRatio=(float)result.width/result.height;
        }

        private void ClearGifPreview()
        {
            if(gifPreviewImage!=null)gifPreviewImage.texture=null;
            foreach(var frame in gifPreviewFrames)Release(frame);
            gifPreviewFrames.Clear();
        }

        private void PublishQr()
        {
            if(!photoEnabled || galleryPanel==null || !galleryPanel.activeSelf || photos.Count==0)return;
            try
            {
                server ??= new ThoSouvenirServer(downloadPort);
                if(!server.Start(out string error))
                {
                    if(qrStatusText!=null)qrStatusText.text="QR unavailable: "+error;
                    return;
                }
                sessionToken ??= ThoSouvenirServer.NewToken();
                string folder=Path.Combine(Application.persistentDataPath,"ThoPhotos",sessionId);
                sessionUrl=server.Register(sessionToken,folder,photos.Select(photo=>photo.path),
                    gifPath,TimeSpan.FromMinutes(sessionExpirationMinutes));
                if(string.IsNullOrEmpty(sessionUrl))
                    throw new InvalidOperationException("Download session was not registered");
                RenderQr(sessionUrl);
                if(qrStatusText!=null)qrStatusText.text="Scan to download your memories";
            }
            catch(Exception exception)
            {
                if(qrImage!=null)qrImage.gameObject.SetActive(false);
                if(qrStatusText!=null)qrStatusText.text="QR failed: "+exception.Message;
                Debug.LogError("[Thọ QR] "+exception);
            }
        }

        private void RenderQr(string url)
        {
            if(qrImage==null || string.IsNullOrEmpty(url))return;
            if(qrTexture!=null)Release(qrTexture);
            using(var generator=new QRCoder.QRCodeGenerator())
            using(var data=generator.CreateQrCode(url,QRCoder.QRCodeGenerator.ECCLevel.Q))
            {
                int cells=data.ModuleMatrix.Count;
                const int border=4, pixelsPerCell=8;
                int size=(cells+border*2)*pixelsPerCell;
                var pixels=new Color32[size*size];
                Color32 ink=new Color32(43,36,80,255);
                Color32 paper=new Color32(255,250,235,255);
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    int cx=x/pixelsPerCell-border,cy=(size-1-y)/pixelsPerCell-border;
                    bool dark=cx>=0 && cy>=0 && cx<cells && cy<cells && data.ModuleMatrix[cy][cx];
                    pixels[y*size+x]=dark?ink:paper;
                }
                qrTexture=new Texture2D(size,size,TextureFormat.RGBA32,false);
                qrTexture.filterMode=FilterMode.Point;
                qrTexture.SetPixels32(pixels);qrTexture.Apply(false,false);
                qrImage.texture=qrTexture;
                qrImage.gameObject.SetActive(true);
            }
        }

        public void SaveGif()
        {
            if(gifPath==null || !File.Exists(gifPath))return;
            string folder=Path.Combine(Application.persistentDataPath,"ThoPhotos","Saved");
            Directory.CreateDirectory(folder);
            string destination=Path.Combine(folder,$"{sessionId}_souvenir.gif");
            File.Copy(gifPath,destination,true);
            if(gifStatusText!=null)gifStatusText.text="GIF saved locally";
        }

        public void DeleteCurrentSession()
        {
            string folder=Path.Combine(Application.persistentDataPath,"ThoPhotos",sessionId);
            if(sessionToken!=null)server?.Delete(sessionToken);
            if(Directory.Exists(folder))Directory.Delete(folder,true);
            foreach(var photo in photos)
            {
                string saved=Path.Combine(Application.persistentDataPath,"ThoPhotos","Saved",
                    $"{sessionId}_round_{photo.round:00}.png");
                if(File.Exists(saved))File.Delete(saved);
            }
            string savedGif=Path.Combine(Application.persistentDataPath,"ThoPhotos","Saved",
                $"{sessionId}_souvenir.gif");
            if(File.Exists(savedGif))File.Delete(savedGif);
            gifTask=null; // A pending GIF must not recreate explicitly deleted media.
            ResetSession();
            ShowGallery("Session media deleted");
        }

        private void OnDestroy()
        {
            server?.Dispose();
            ClearGifPreview();
            if(qrTexture!=null)Release(qrTexture);
        }

        public void SaveSelectedPhoto()
        {
            if (photos.Count==0)return;
            var photo=photos[selectedIndex];
            string folder=Path.Combine(Application.persistentDataPath,"ThoPhotos","Saved");
            Directory.CreateDirectory(folder);
            string destination=Path.Combine(folder,$"{sessionId}_round_{photo.round:00}.png");
            File.Copy(photo.path,destination,true);
            if (galleryStatusText != null)galleryStatusText.text=$"Saved: {Path.GetFileName(destination)}";
            Debug.Log($"[Thọ photo] Gallery copy saved to {destination}");
        }

        public void DeleteSelectedPhoto()
        {
            if (photos.Count==0)return;
            var photo=photos[selectedIndex];
            if (File.Exists(photo.path))File.Delete(photo.path);
            string saved=Path.Combine(Application.persistentDataPath,"ThoPhotos","Saved",$"{sessionId}_round_{photo.round:00}.png");
            if (File.Exists(saved))File.Delete(saved);
            if (photo.texture != null)Release(photo.texture);
            photos.RemoveAt(selectedIndex);
            RebuildThumbnails();
            SelectPhoto(Mathf.Min(selectedIndex,photos.Count-1));
            GenerateGif();
            server?.Update(sessionToken,photos.Select(item=>item.path),gifPath);
            bool available=photos.Count>0;
            if(saveButton!=null)saveButton.interactable=available;
            if(deleteButton!=null)deleteButton.interactable=available;
            if(previousButton!=null)previousButton.interactable=available;
            if(nextButton!=null)nextButton.interactable=available;
            if(saveGifButton!=null)saveGifButton.interactable=false;
        }
        private static void Release(UnityEngine.Object value)
        {
            if(value==null)return;
            if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LivingNation.Presentation
{
    // Visual evidence without screen scraping (R03): started with
    //   LivingNationPrototype.exe -capture C:\path\shot.png [-captureDelay 6]
    // the player renders its own frame buffer to PNG after the delay and quits. Without the
    // argument nothing is created. Captures only this game's image, never other windows.
    internal sealed class LaunchCapture : MonoBehaviour
    {
        private string path;
        private float delay = 6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            string target = null;
            float wait = 6f;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-capture") target = args[i + 1];
                else if (args[i] == "-captureDelay") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out wait);
            }
            if (string.IsNullOrEmpty(target)) return;
            Application.runInBackground = true; // keep rendering while another window has focus
            var host = new GameObject("LaunchCapture");
            DontDestroyOnLoad(host);
            var capture = host.AddComponent<LaunchCapture>();
            capture.path = target;
            capture.delay = Mathf.Clamp(wait, 1f, 120f);
        }

        private static void Submit(VisualElement root, string buttonName)
        {
            var button = root.Q<Button>(buttonName);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private IEnumerator Start()
        {
            PrototypeBootstrap game = null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (game == null || !game.Ready)
            {
                game = FindAnyObjectByType<PrototypeBootstrap>();
                if (Time.realtimeSinceStartup > deadline) { Debug.LogError("[LaunchCapture] Game not ready."); Application.Quit(1); yield break; }
                yield return null;
            }
            // A hidden player has no readable swap-chain buffer. Render this game's camera and
            // UI into dedicated targets instead; it never reads another application/window.
            var args = Environment.GetCommandLineArgs();
            int economyIndex=Array.IndexOf(args,"-economyTab");
            if(economyIndex>=0 && economyIndex+1<args.Length)
            {
                var uiRoot=game.GetComponent<UIDocument>().rootVisualElement;
                var slot=uiRoot.Q("stock-food");
                using(var click=ClickEvent.GetPooled()){click.target=slot; slot.SendEvent(click);}
                Submit(uiRoot,"economy-tab-"+args[economyIndex+1]);
            }
            int panelIndex = Array.IndexOf(args,"-realmPanel");
            if (panelIndex >= 0 && panelIndex+1 < args.Length)
            {
                var uiRoot = game.GetComponent<UIDocument>().rootVisualElement;
                Submit(uiRoot,"realm-"+args[panelIndex+1]);
                if (Array.IndexOf(args,"-previewDistricts")>=0) Submit(uiRoot,"district-filter-3");
                if (Array.IndexOf(args,"-previewHeroes")>=0)
                    foreach (string tier in new[]{"silver","gold","gold"}) Submit(uiRoot,"grail-summon-"+tier);
                if(Array.IndexOf(args,"-previewRaid")>=0)
                {
                    Submit(uiRoot,"joint-formation");
                    Submit(uiRoot,"tribulation-trigger-btn");
                    Submit(uiRoot,"grail-close");
                    if(Array.IndexOf(args,"-previewReport")>=0)
                    {
                        for(int i=0;i<900 && game.World.Director.Tribulation.IsWaveActive;i++)
                            game.World.Tick();
                        Submit(uiRoot,"keep-watch");
                    }
                }
                if (Array.IndexOf(args,"-previewPatrons")>=0)
                    foreach (int p in new[]{0,1,2}) Submit(uiRoot,"patron-"+p);
            }
            if (Array.IndexOf(args, "-atlasArt") >= 0) Submit(game.GetComponent<UIDocument>().rootVisualElement,"open-atlas");
            if (Array.IndexOf(args, "-closeArt") >= 0) game.SetPlayView(PlayCameraMode.HeroFollow);
            if (Array.IndexOf(args, "-councilView") >= 0)
            {
                var root = game.GetComponent<UIDocument>().rootVisualElement;
                Submit(root, "open-realm-direction");
                if (Array.IndexOf(args, "-previewTrade") >= 0) Submit(root, "policy-prosperity");
            }
            if (Array.IndexOf(args, "-settingsView") >= 0) Submit(game.GetComponent<UIDocument>().rootVisualElement, "settings-button");
            if (Array.IndexOf(args, "-techView") >= 0) game.ToggleCodex("tech");
            Camera camera = game.GetComponentInChildren<Camera>();
            var settings = game.GetComponent<UIDocument>().panelSettings;
            int width = Mathf.Max(320, Screen.width), height = Mathf.Max(180, Screen.height);
            var scene = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var ui = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            scene.Create(); ui.Create();
            camera.targetTexture = scene;
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = Color.clear;
            using (var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"))
            {
                yield return new WaitForSecondsRealtime(Mathf.Min(delay * .5f, 3f));
                double begin = Time.realtimeSinceStartupAsDouble, elapsed = 0;
                int samples = 0, valid = 0;
                long total = 0;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = scene };
                do
                {
                    yield return null;
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    samples++;
                    if (draws.Valid && draws.LastValue > 0) { total += draws.LastValue; valid++; }
                    elapsed = Time.realtimeSinceStartupAsDouble - begin;
                } while (elapsed < delay - Mathf.Min(delay * .5f, 3f));
                Debug.Log($"[ArtMetrics] {width}x{height} frames={samples} fps={samples/elapsed:F2} ms={elapsed*1000/samples:F2} allocatedMiB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576.0:F2} draws={(valid == 0 ? -1 : total/(double)valid):F1}");
            }
            yield return new WaitForEndOfFrame();
            Texture2D shot = null, overlay = null;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = scene });
                shot = ReadTarget(scene);
                overlay = ReadTarget(ui);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllBytes(System.IO.Path.ChangeExtension(path, ".world.png"), shot.EncodeToPNG());
                System.IO.File.WriteAllBytes(System.IO.Path.ChangeExtension(path, ".ui.png"), overlay.EncodeToPNG());
                Color32[] background = shot.GetPixels32(), foreground = overlay.GetPixels32();
                // UI Toolkit's render target uses premultiplied alpha.
                for (int i = 0; i < background.Length; i++)
                {
                    int inverse = 255 - foreground[i].a;
                    background[i] = new Color32(
                        (byte)Mathf.Min(255, foreground[i].r + (background[i].r * inverse + 127) / 255),
                        (byte)Mathf.Min(255, foreground[i].g + (background[i].g * inverse + 127) / 255),
                        (byte)Mathf.Min(255, foreground[i].b + (background[i].b * inverse + 127) / 255), 255);
                }
                shot.SetPixels32(background); shot.Apply();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("[LaunchCapture] saved " + path);
            }
            catch (Exception error) { Debug.LogError("[LaunchCapture] " + error.Message); }
            finally
            {
                camera.targetTexture = null; settings.targetTexture = null;
                Destroy(shot); Destroy(overlay); scene.Release(); ui.Release(); Destroy(scene); Destroy(ui);
            }
            Application.Quit();
        }

        private static Texture2D ReadTarget(RenderTexture target)
        {
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                var texture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
                return texture;
            }
            finally { RenderTexture.active = previous; }
        }
    }
}

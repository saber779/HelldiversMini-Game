using UnityEngine;

namespace MiniHelldivers
{
    public static class DisplaySettings
    {
        private const string Prefix="MiniHelldivers.Display.";
        public static readonly Vector2Int[] Sizes={new Vector2Int(960,640),new Vector2Int(1280,720),
            new Vector2Int(1366,768),new Vector2Int(1600,900),new Vector2Int(1920,1080),new Vector2Int(2560,1440)};
        public static FullScreenMode Mode {get {return Screen.fullScreenMode==FullScreenMode.Windowed?FullScreenMode.Windowed:FullScreenMode.FullScreenWindow;} }
        public static Vector2Int Fit(Vector2Int size,FullScreenMode mode,int desktopWidth,int desktopHeight)
        {
            int w=Mathf.Max(640,desktopWidth-(mode==FullScreenMode.Windowed?32:0));
            int h=Mathf.Max(480,desktopHeight-(mode==FullScreenMode.Windowed?80:0));
            float scale=Mathf.Min(1f,w/(float)Mathf.Max(1,size.x),h/(float)Mathf.Max(1,size.y));
            return new Vector2Int(Mathf.Max(640,Mathf.RoundToInt(size.x*scale)),Mathf.Max(480,Mathf.RoundToInt(size.y*scale)));
        }
        public static Vector2Int Apply(Vector2Int size,FullScreenMode mode)
        {
            mode=mode==FullScreenMode.Windowed?FullScreenMode.Windowed:FullScreenMode.FullScreenWindow;
            Resolution desktop=Screen.currentResolution;
            Vector2Int actual=Fit(size,mode,desktop.width,desktop.height);
            Screen.SetResolution(actual.x,actual.y,mode);
            PlayerPrefs.SetInt(Prefix+"Width",actual.x);PlayerPrefs.SetInt(Prefix+"Height",actual.y);
            PlayerPrefs.SetInt(Prefix+"Mode",(int)mode);PlayerPrefs.Save();return actual;
        }
        internal static void RestoreSaved()
        {
            if(!PlayerPrefs.HasKey(Prefix+"Width"))return;
            Apply(new Vector2Int(PlayerPrefs.GetInt(Prefix+"Width",1280),PlayerPrefs.GetInt(Prefix+"Height",720)),
                (FullScreenMode)PlayerPrefs.GetInt(Prefix+"Mode",(int)FullScreenMode.Windowed));
        }
        public static void Reset(){Apply(new Vector2Int(1280,720),FullScreenMode.Windowed);}
    }
}

using System;
using System.Diagnostics;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

/// <summary>
/// Overlay internal QA untuk memantau performa game langsung di layar perangkat
/// (FPS, CPU Main Thread & % CPU proses, RAM Unity, dan Resolusi aktif).
/// Tidak perlu dipasang manual di scene karena otomatis aktif lewat RuntimeInitializeOnLoadMethod.
/// </summary>
public class PerformanceMonitorQA : MonoBehaviour
{
    // Ubah ke false sebelum build APK final untuk responden Beta Testing.
    private const bool AktifUntukTesting = true;
    private const float IntervalUpdateDetik = 0.5f;

    private static PerformanceMonitorQA instance;

    private ProfilerRecorder mainThreadRecorder;
    private Process prosesSaatIni;
    private TimeSpan cpuSebelumnya;
    private bool bisaBacaProsesCpu = true;

    private float akumulasiWaktu;
    private int jumlahFrame;
    private string teksStatistik = "Mengukur performa...";
    private bool tampilkanOverlay = true;

    private GUIStyle gayaKotak;
    private GUIStyle gayaTeks;
    private GUIStyle gayaTombol;
    private Texture2D teksturLatar;
    private readonly StringBuilder sb = new StringBuilder(160);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InisialisasiOtomatis()
    {
        if (!AktifUntukTesting || instance != null) return;

        GameObject go = new GameObject("PerformanceMonitorQA");
        instance = go.AddComponent<PerformanceMonitorQA>();
        DontDestroyOnLoad(go);
    }

    private void OnEnable()
    {
        mainThreadRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);

        try
        {
            prosesSaatIni = Process.GetCurrentProcess();
            cpuSebelumnya = prosesSaatIni.TotalProcessorTime;
        }
        catch
        {
            bisaBacaProsesCpu = false;
        }
    }

    private void OnDisable()
    {
        mainThreadRecorder.Dispose();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (teksturLatar != null) Destroy(teksturLatar);
    }

    private void Update()
    {
        jumlahFrame++;
        akumulasiWaktu += Time.unscaledDeltaTime;

        if (akumulasiWaktu < IntervalUpdateDetik) return;

        PerbaruiStatistik();
        jumlahFrame = 0;
        akumulasiWaktu = 0f;
    }

    private void PerbaruiStatistik()
    {
        float fps = jumlahFrame / akumulasiWaktu;
        float frameMs = (akumulasiWaktu / jumlahFrame) * 1000f;

        double mainThreadMs = mainThreadRecorder.Valid && mainThreadRecorder.Count > 0
            ? mainThreadRecorder.LastValue * 1e-6
            : frameMs;

        sb.Clear();
        sb.Append("QA PERF [").Append(SceneManager.GetActiveScene().name).Append("] | ")
          .Append(Screen.width).Append('x').Append(Screen.height).Append('\n')
          .Append("FPS : ").Append(fps.ToString("0.0")).Append(" (").Append(frameMs.ToString("0.0")).Append(" ms)\n")
          .Append("CPU : ").Append(mainThreadMs.ToString("0.0")).Append(" ms");

        if (bisaBacaProsesCpu && prosesSaatIni != null)
        {
            try
            {
                TimeSpan cpuSekarang = prosesSaatIni.TotalProcessorTime;
                double deltaCpuMs = (cpuSekarang - cpuSebelumnya).TotalMilliseconds;
                cpuSebelumnya = cpuSekarang;

                double persenCpu = (deltaCpuMs / (akumulasiWaktu * 1000.0 * Mathf.Max(1, Environment.ProcessorCount))) * 100.0;
                sb.Append(" (Proses: ").Append(persenCpu.ToString("0.0")).Append("%)");
            }
            catch
            {
                bisaBacaProsesCpu = false;
            }
        }

        float ramTerpakaiMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
        float ramTotalMb = Profiler.GetTotalReservedMemoryLong() / (1024f * 1024f);

        sb.Append("\nRAM : ").Append(ramTerpakaiMb.ToString("0.0")).Append(" / ").Append(ramTotalMb.ToString("0.0")).Append(" MB");
        teksStatistik = sb.ToString();
    }

    private void SiapkanGayaGUI()
    {
        if (gayaKotak != null) return;

        teksturLatar = new Texture2D(1, 1);
        teksturLatar.SetPixel(0, 0, new Color(0.04f, 0.08f, 0.06f, 0.82f));
        teksturLatar.Apply();

        gayaKotak = new GUIStyle(GUI.skin.box)
        {
            normal = { background = teksturLatar }
        };

        gayaTeks = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            richText = false,
            normal = { textColor = new Color(0.85f, 1f, 0.85f, 1f) }
        };

        gayaTombol = new GUIStyle(GUI.skin.button)
        {
            fontSize = 12
        };
    }

    private void OnGUI()
    {
        SiapkanGayaGUI();

        float skala = Mathf.Max(0.75f, Screen.height / 720f);
        Matrix4x4 matrixAsli = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(skala, skala, 1f));

        float lebarReferensi = Screen.width / skala;
        float lebarKotak = 305f;
        float posX = lebarReferensi - lebarKotak - 12f;
        float posY = 74f;

        if (tampilkanOverlay)
        {
            Rect areaKotak = new Rect(posX, posY, lebarKotak, 84f);
            GUI.Box(areaKotak, GUIContent.none, gayaKotak);
            GUI.Label(new Rect(posX + 10f, posY + 4f, lebarKotak - 44f, 76f), teksStatistik, gayaTeks);

            if (GUI.Button(new Rect(posX + lebarKotak - 30f, posY + 4f, 24f, 22f), "X", gayaTombol))
            {
                tampilkanOverlay = false;
            }
        }
        else
        {
            if (GUI.Button(new Rect(lebarReferensi - 76f, posY, 64f, 24f), "PERF", gayaTombol))
            {
                tampilkanOverlay = true;
            }
        }

        GUI.matrix = matrixAsli;
    }
}

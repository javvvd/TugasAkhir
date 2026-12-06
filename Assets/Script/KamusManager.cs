using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Yarn.Unity;

public class KamusManager : MonoBehaviour
{
    public static KamusManager Instance { get; private set; }

    [Header("Referensi UI (Otomatis dicari jika kosong)")]
    public GameObject tombolBukaKamus;
    public GameObject panelKamusModal;

    [Header("Penunjuk Arah Kamus")]
    public GameObject penunjukKamus;
    [SerializeField] private float jarakAyunPanah = 14f;
    [SerializeField] private float kecepatanAyunPanah = 4.5f;

    private Coroutine coroutineAnimasiPanah;
    private RectTransform rectPenunjukKamus;
    private Vector2 posisiAwalPenunjuk;

    // Data statis di RAM untuk lompatan babak (0ms, tanpa beban I/O disk PlayerPrefs)
    public static string TargetNodeLompatan = "";
    public static int SaldoLompatan = 5000000;

    private bool sedangLompatBabak = false;
    private string nodeTujuanAktif = "";
    private int saldoTujuanAktif = 5000000;
    private ScrollRect scrollRectKamus;

    void Awake()
    {
        Instance = this;

        // Jika ada request lompat babak dari Main Menu, alihkan startNode DialogueRunner sebelum Start() berjalan
        if (!string.IsNullOrEmpty(TargetNodeLompatan))
        {
            sedangLompatBabak = true;
            nodeTujuanAktif = TargetNodeLompatan;
            saldoTujuanAktif = SaldoLompatan;

            // Langsung bersihkan variabel statis agar sesi berikutnya kembali normal
            TargetNodeLompatan = "";

            DialogueRunner runner = FindFirstObjectByType<DialogueRunner>();
            if (runner != null)
            {
                runner.startNode = nodeTujuanAktif;
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        InisialisasiUI();

        if (sedangLompatBabak)
        {
            StartCoroutine(TerapkanKondisiAwalBabak());
        }
    }

    private void InisialisasiUI()
    {
        // 1. Cari otomatis jika belum di-drag ke Inspector
        if (tombolBukaKamus == null || panelKamusModal == null)
        {
            Canvas canvasUtama = null;
            GameObject uiGo = GameObject.Find("UI");
            if (uiGo != null) canvasUtama = uiGo.GetComponent<Canvas>();
            if (canvasUtama == null) canvasUtama = FindFirstObjectByType<Canvas>();

            if (canvasUtama != null)
            {
                Transform canvasT = canvasUtama.transform;
                if (tombolBukaKamus == null)
                {
                    Transform tBtn = canvasT.Find("TombolKamusSaham");
                    if (tBtn != null) tombolBukaKamus = tBtn.gameObject;
                }
                if (panelKamusModal == null)
                {
                    Transform tModal = canvasT.Find("PanelKamusModal");
                    if (tModal != null) panelKamusModal = tModal.gameObject;
                }
            }
        }

        // 2. Pasang event click tombol buka kamus
        if (tombolBukaKamus != null)
        {
            Button btn = tombolBukaKamus.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(BukaKamus);
                btn.onClick.AddListener(BukaKamus);
            }
        }

        // 3. Cache ScrollRect dan pasang event click tombol tutup di dalam modal
        if (panelKamusModal != null)
        {
            scrollRectKamus = panelKamusModal.GetComponentInChildren<ScrollRect>(true);
            PasangListenerTombolTutup(panelKamusModal);
            panelKamusModal.SetActive(false);
        }

        // 4. Sembunyikan penunjuk arah kamus di awal permainan
        if (penunjukKamus == null && tombolBukaKamus != null)
            penunjukKamus = tombolBukaKamus.transform.Find("PenunjukKamus")?.gameObject;

        if (penunjukKamus != null)
        {
            rectPenunjukKamus = penunjukKamus.GetComponent<RectTransform>();
            if (rectPenunjukKamus != null) posisiAwalPenunjuk = rectPenunjukKamus.anchoredPosition;
            penunjukKamus.SetActive(false);
        }
    }

    private void PasangListenerTombolTutup(GameObject modal)
    {
        if (modal == null) return;

        Button[] buttons = modal.GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            string n = btn.name.ToLower();
            if (n.Contains("tutup") || n.Contains("close") || n.Contains("tomboltutup") || n.Contains("labelx"))
            {
                btn.onClick.RemoveListener(TutupKamus);
                btn.onClick.AddListener(TutupKamus);
            }
        }
    }

    public void BukaKamus()
    {
        SembunyikanPanahKamus();

        if (panelKamusModal != null)
        {
            panelKamusModal.SetActive(true);

            if (scrollRectKamus != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRectKamus.verticalNormalizedPosition = 1f;
            }

            AudioManager.Instance?.PutarSFX("klik");
        }
    }

    public void TutupKamus()
    {
        if (panelKamusModal != null)
        {
            panelKamusModal.SetActive(false);
            AudioManager.Instance?.PutarSFX("klik");
        }
    }

    [YarnCommand("tampilkan_panah_kamus")]
    public void TampilkanPanahKamus()
    {
        if (penunjukKamus == null || (panelKamusModal != null && panelKamusModal.activeSelf)) return;

        if (coroutineAnimasiPanah != null) StopCoroutine(coroutineAnimasiPanah);
        penunjukKamus.SetActive(true);
        coroutineAnimasiPanah = StartCoroutine(AnimasiPanahKamus());
    }

    [YarnCommand("sembunyikan_panah_kamus")]
    public void SembunyikanPanahKamus()
    {
        if (coroutineAnimasiPanah != null)
        {
            StopCoroutine(coroutineAnimasiPanah);
            coroutineAnimasiPanah = null;
        }

        if (rectPenunjukKamus != null)
        {
            rectPenunjukKamus.anchoredPosition = posisiAwalPenunjuk;
            rectPenunjukKamus.localScale = Vector3.one;
        }

        if (penunjukKamus != null) penunjukKamus.SetActive(false);
    }

    private IEnumerator AnimasiPanahKamus()
    {
        for (float t = 0f; penunjukKamus != null && penunjukKamus.activeInHierarchy; t += Time.deltaTime)
        {
            if (rectPenunjukKamus != null)
            {
                float ayunan = (Mathf.Sin(t * kecepatanAyunPanah) + 1f) * 0.5f;
                float skala = 1f + 0.05f * Mathf.Sin(t * kecepatanAyunPanah);
                rectPenunjukKamus.anchoredPosition = posisiAwalPenunjuk + new Vector2(ayunan * jarakAyunPanah, 0f);
                rectPenunjukKamus.localScale = new Vector3(skala, skala, 1f);
            }
            yield return null;
        }
        coroutineAnimasiPanah = null;
    }

    private void OnDisable() => SembunyikanPanahKamus();

    // ================= LOGIKA LOMPATAN PERCABANGAN CERITA =================
    private IEnumerator TerapkanKondisiAwalBabak()
    {
        // Tunggu 1 frame agar seluruh Start() manager lain selesai dieksekusi
        yield return null;

        // 1. Sesuaikan Saldo Tabungan
        FindFirstObjectByType<UangManager>()?.SetSaldo(saldoTujuanAktif);

        // 2. Set Kamera langsung ke Meja menghadap Laptop/HP
        PengendaliKamera camMgr = PengendaliKamera.Instance != null ? PengendaliKamera.Instance : FindFirstObjectByType<PengendaliKamera>();
        camMgr?.SetKameraInstan("meja");

        // 3. Sembunyikan Tugas Pembuka
        FindFirstObjectByType<TugasManager>()?.SembunyikanTugas();

        // 4. Terangkan layar (Fade In) jika node tujuan tidak memulai dengan fade_out sendiri
        if (nodeTujuanAktif != "Fase_Anjlok_Hold")
        {
            FindFirstObjectByType<TransisiLayar>()?.FadeIn();
            AudioManager.Instance?.PutarBGM("santai");
        }
    }
}

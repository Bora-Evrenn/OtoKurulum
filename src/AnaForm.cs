using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace OtoKurulum
{
    /// <summary>
    /// Koyu temalı ana pencere: uygulama listesi + tek "KUR" düğmesi + canlı günlük.
    /// </summary>
    public sealed class AnaForm : Form
    {
        private readonly List<Paket> _paketler;
        private readonly List<CheckBox> _kutular = new List<CheckBox>();
        private readonly List<Label> _durumEtiketleri = new List<Label>();
        private readonly List<string> _onSecim;
        private readonly bool _otomatikBaslat;

        private IlerlemeCubugu _ilerleme;
        private RichTextBox _txtLog;
        private Label _lblDurum;
        private Label _lblWinget;
        private Label _lblYetki;
        private Button _btnKur;
        private Button _btnDurdur;
        private Button _btnTumu;
        private Button _btnTemizle;
        private CheckBox _chkMasaustu;
        private CheckBox _chkGorev;
        private CheckBox _chkTarayici;

        private Kurulum _kurulum;
        private bool _calisiyor;
        private int _dy;   // liste kartının ek yüksekliği (yerleşim kaydırması)

        public AnaForm(List<string> onSecim, bool otomatikBaslat)
        {
            _paketler = Paket.Katalog();
            _onSecim = onSecim;
            _otomatikBaslat = otomatikBaslat;

            BuildUi();

            Log.Message += GunlugeEkle;
            Log.Info("OtoKurulum açıldı. Yönetici yetkisi: {0}", Yonetici.Yetkili() ? "VAR" : "YOK");

            Load += delegate
            {
                DurumlariTazele();
                if (_otomatikBaslat) OtomatikBaslatZamanla();
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        private void BuildUi()
        {
            Text = "OtoKurulum — toplu uygulama kurulumu";
            // Liste kartı paket sayısına göre büyür; altındaki her şey "dy" kadar kayar.
            int kartYuksekligi = 16 + _paketler.Count * 40;
            int dy = kartYuksekligi - 376;
            _dy = dy;

            ClientSize = new Size(780, 740 + dy);
            MinimumSize = new Size(796, 780 + dy);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;

            TryLoadIcon();

            PictureBox logo = new PictureBox();
            logo.Location = new Point(18, 14);
            logo.Size = new Size(40, 40);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Color.Transparent;
            try { logo.Image = Logo.Render(80); }
            catch { }
            Controls.Add(logo);

            Controls.Add(Theme.MakeLabel("OtoKurulum", 68, 10, 380, 28,
                new Font("Segoe UI", 15f, FontStyle.Bold), Theme.Text));

            Controls.Add(Theme.MakeLabel(
                "Seçtiğin uygulamaları tek tıkla indirir, imza ile doğrular ve sessizce kurar",
                70, 38, 470, 18, new Font("Segoe UI", 9f), Theme.Muted));

            _lblWinget = Theme.MakeLabel("winget: kontrol ediliyor...", 470, 14, 292, 18,
                new Font("Segoe UI", 9f), Theme.Muted);
            _lblWinget.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(_lblWinget);

            _lblYetki = Theme.MakeLabel("", 470, 34, 292, 18,
                new Font("Segoe UI", 9f), Theme.Muted);
            _lblYetki.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(_lblYetki);

            Panel kart = Theme.MakeCard(18, 76, 744, kartYuksekligi);
            kart.AutoScroll = true;   // uygulama sayısı artarsa liste kaydırılabilir
            Controls.Add(kart);

            for (int i = 0; i < _paketler.Count; i++)
                kart.Controls.Add(SatirOlustur(i, _paketler[i], 8 + i * 40));

            _btnTumu = Theme.MakeButton("Tümünü seç", 18, 460 + dy, 112, 34, false);
            _btnTumu.Click += delegate { TumunuSec(true); };
            Controls.Add(_btnTumu);

            _btnTemizle = Theme.MakeButton("Seçimi temizle", 136, 460 + dy, 130, 34, false);
            _btnTemizle.Click += delegate { TumunuSec(false); };
            Controls.Add(_btnTemizle);

            Controls.Add(Theme.MakeLabel("Her indirme imza + SHA-256\nile doğrulanır",
                280, 460 + dy, 190, 34, new Font("Segoe UI", 8f), Theme.Muted));

            _btnDurdur = Theme.MakeButton("Durdur", 476, 460 + dy, 78, 34, false);
            _btnDurdur.Enabled = false;
            _btnDurdur.Click += delegate
            {
                if (_kurulum != null) _kurulum.IptalEt();
            };
            Controls.Add(_btnDurdur);

            _btnKur = Theme.MakeButton("SEÇİLENLERİ KUR", 562, 458 + dy, 200, 40, true);
            _btnKur.Click += delegate { KurTiklandi(); };
            Controls.Add(_btnKur);

            // Kurulum sonrası seçenekler
            _chkMasaustu = SecenekKutusu("Masaüstü kısayolu oluştur", 20, 190, Kisayol.Masaustu);
            _chkMasaustu.CheckedChanged += delegate { Kisayol.Masaustu = _chkMasaustu.Checked; };
            _chkGorev = SecenekKutusu("Görev çubuğuna sabitle", 215, 180, Kisayol.GorevCubugu);
            _chkGorev.CheckedChanged += delegate { Kisayol.GorevCubugu = _chkGorev.Checked; };
            _chkTarayici = SecenekKutusu("Firefox Dev Edition varsayılan tarayıcı olsun", 400, 360, Varsayilan.Etkin);
            _chkTarayici.CheckedChanged += delegate { Varsayilan.Etkin = _chkTarayici.Checked; };

            _ilerleme = new IlerlemeCubugu();
            _ilerleme.Location = new Point(20, 538 + dy);
            _ilerleme.Size = new Size(740, 8);
            Controls.Add(_ilerleme);

            _lblDurum = Theme.MakeLabel("Hazır. Kurmak istediklerini seçtikten sonra \"SEÇİLENLERİ KUR\" düğmesine bas.",
                20, 550 + dy, 740, 20, new Font("Segoe UI", 9f), Theme.Muted);
            Controls.Add(_lblDurum);

            _lblYetki.Text = Yonetici.Yetkili()
                ? "Yönetici yetkisi: VAR"
                : "Yönetici yetkisi: YOK (gerekirse sorulacak)";

            GunlukKartiniOlustur();
        }

        private CheckBox SecenekKutusu(string metin, int x, int genislik, bool secili)
        {
            CheckBox kutu = new CheckBox();
            kutu.Text = metin;
            kutu.Font = new Font("Segoe UI", 9f);
            kutu.ForeColor = Theme.Text;
            kutu.BackColor = Theme.Background;
            kutu.FlatStyle = FlatStyle.Flat;
            kutu.Location = new Point(x, 506 + _dy);
            kutu.Size = new Size(genislik, 22);
            kutu.Checked = secili;
            kutu.Cursor = Cursors.Hand;
            Controls.Add(kutu);
            return kutu;
        }

        private Panel SatirOlustur(int indeks, Paket p, int y)
        {
            Panel satir = new Panel();
            satir.Location = new Point(10, y);
            satir.Size = new Size(724, 40);
            satir.BackColor = Color.Transparent;

            CheckBox kutu = new CheckBox();
            kutu.Text = p.Ad;
            kutu.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            kutu.ForeColor = Theme.Text;
            kutu.BackColor = Theme.Surface;
            kutu.FlatStyle = FlatStyle.Flat;
            kutu.Location = new Point(8, 0);
            kutu.Size = new Size(500, 22);
            kutu.Tag = p;
            kutu.Checked = _onSecim == null || _onSecim.Contains(p.Anahtar);
            kutu.Cursor = Cursors.Hand;
            satir.Controls.Add(kutu);
            _kutular.Add(kutu);

            Label aciklama = Theme.MakeLabel(p.Aciklama, 32, 21, 520, 17,
                new Font("Segoe UI", 8.25f), Theme.Muted);
            satir.Controls.Add(aciklama);

            Label durum = Theme.MakeLabel(p.DurumMetni(), 540, 0, 172, 20,
                new Font("Segoe UI", 9f, FontStyle.Bold), Theme.Muted);
            durum.TextAlign = ContentAlignment.MiddleRight;
            satir.Controls.Add(durum);
            _durumEtiketleri.Add(durum);

            // Satırın herhangi bir yerine tıklamak seçimi değiştirir.
            EventHandler degistir = delegate { kutu.Checked = !kutu.Checked; };
            satir.Click += degistir;
            aciklama.Click += degistir;
            durum.Click += degistir;

            if (indeks < _paketler.Count - 1)
            {
                Panel cizgi = new Panel();
                cizgi.Location = new Point(8, 39);
                cizgi.Size = new Size(708, 1);
                cizgi.BackColor = Theme.Border;
                satir.Controls.Add(cizgi);
            }

            return satir;
        }

        private void GunlukKartiniOlustur()
        {
            Panel logKart = Theme.MakeCard(18, 574 + _dy, 744, 150);
            Controls.Add(logKart);

            Label lblLogBaslik = Theme.MakeLabel("İşlem günlüğü", 12, 8, 200, 18,
                new Font("Segoe UI", 9f, FontStyle.Bold), Theme.Muted);
            logKart.Controls.Add(lblLogBaslik);

            LinkLabel lnkDosya = new LinkLabel();
            lnkDosya.Text = "günlük dosyası";
            lnkDosya.Location = new Point(620, 8);
            lnkDosya.Size = new Size(112, 18);
            lnkDosya.TextAlign = ContentAlignment.MiddleRight;
            lnkDosya.Font = new Font("Segoe UI", 8.75f);
            lnkDosya.LinkColor = Theme.Accent;
            lnkDosya.ActiveLinkColor = Theme.AccentDark;
            lnkDosya.LinkBehavior = LinkBehavior.HoverUnderline;
            lnkDosya.BackColor = Color.Transparent;
            lnkDosya.LinkClicked += delegate { GunlukAc(); };
            logKart.Controls.Add(lnkDosya);

            _txtLog = new RichTextBox();
            _txtLog.Location = new Point(12, 30);
            _txtLog.Size = new Size(720, 106);
            _txtLog.BackColor = Theme.Input;
            _txtLog.ForeColor = Theme.Text;
            _txtLog.BorderStyle = BorderStyle.None;
            _txtLog.ReadOnly = true;
            _txtLog.WordWrap = false;
            _txtLog.ScrollBars = RichTextBoxScrollBars.Vertical;
            _txtLog.Font = new Font("Consolas", 8.5f);
            _txtLog.DetectUrls = false;
            logKart.Controls.Add(_txtLog);
        }

        private void TryLoadIcon()
        {
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }
        }

        // ------------------------------------------------------------- yardımcılar

        private void TumunuSec(bool secili)
        {
            for (int i = 0; i < _kutular.Count; i++)
                _kutular[i].Checked = secili;
        }

        private List<Paket> Secilenler()
        {
            List<Paket> secili = new List<Paket>();
            for (int i = 0; i < _kutular.Count; i++)
            {
                if (!_kutular[i].Checked) continue;
                Paket p = _kutular[i].Tag as Paket;
                if (p != null) secili.Add(p);
            }
            return secili;
        }

        private static string AnahtarListesi(List<Paket> paketler)
        {
            string[] anahtarlar = new string[paketler.Count];
            for (int i = 0; i < paketler.Count; i++) anahtarlar[i] = paketler[i].Anahtar;
            return string.Join(",", anahtarlar);
        }

        private void OtomatikBaslatZamanla()
        {
            System.Windows.Forms.Timer zamanlayici = new System.Windows.Forms.Timer();
            zamanlayici.Interval = 500;
            zamanlayici.Tick += delegate
            {
                zamanlayici.Stop();
                zamanlayici.Dispose();
                KurTiklandi();
            };
            zamanlayici.Start();
        }

        private void DurumlariTazele()
        {
            Thread isci = new Thread(delegate ()
            {
                try
                {
                    Winget.Kesfet();
                    Algilama.DurumlariTazele(_paketler);
                }
                catch (Exception ex)
                {
                    Log.Warn("Durum kontrolü sırasında hata: {0}", ex.Message);
                }

                if (IsDisposed) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        for (int i = 0; i < _paketler.Count; i++) SatiriGuncelle(i);
                        _lblWinget.Text = Winget.Var
                            ? "winget: " + Winget.Surum
                            : "winget bulunamadı — doğrudan indirme kullanılacak";
                        _lblWinget.ForeColor = Winget.Var ? Theme.Good : Theme.Warn;
                        _lblYetki.Text = Yonetici.Yetkili()
                            ? "Yönetici yetkisi: VAR"
                            : "Yönetici yetkisi: YOK (gerekirse sorulacak)";
                    }));
                }
                catch { }
            });
            isci.IsBackground = true;
            isci.Start();
        }

        private static Color DurumRengi(PaketDurumu durum)
        {
            switch (durum)
            {
                case PaketDurumu.Kurulu:
                case PaketDurumu.Basarili:
                    return Theme.Good;
                case PaketDurumu.Kuruluyor:
                    return Theme.Warn;
                case PaketDurumu.Hatali:
                    return Theme.Danger;
                default:
                    return Theme.Muted;
            }
        }

        private void SatiriGuncelle(int indeks)
        {
            if (indeks < 0 || indeks >= _durumEtiketleri.Count) return;
            Paket p = _paketler[indeks];
            _durumEtiketleri[indeks].Text = p.DurumMetni();
            _durumEtiketleri[indeks].ForeColor = DurumRengi(p.Durum);
        }

        private void ArayuzDurumu(bool etkin)
        {
            _btnKur.Enabled = etkin;
            _btnTumu.Enabled = etkin;
            _btnTemizle.Enabled = etkin;
            _btnDurdur.Enabled = !etkin;
            _btnKur.Text = etkin ? "SEÇİLENLERİ KUR" : "KURULUYOR...";
            for (int i = 0; i < _kutular.Count; i++) _kutular[i].Enabled = etkin;
            _chkMasaustu.Enabled = etkin;
            _chkGorev.Enabled = etkin;
            _chkTarayici.Enabled = etkin;
        }

        // ------------------------------------------------------------ kurulum akışı

        private void KurTiklandi()
        {
            if (_calisiyor) return;

            List<Paket> secili = Secilenler();
            if (secili.Count == 0)
            {
                MessageBox.Show(this, "Önce kurulacak en az bir uygulama seçin.",
                    "OtoKurulum", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!Yonetici.Yetkili() && Yonetici.Gerekli(secili))
            {
                string yoneticiAdlar = "";
                for (int i = 0; i < secili.Count; i++)
                {
                    if (!secili[i].YoneticiGerekir) continue;
                    if (yoneticiAdlar.Length > 0) yoneticiAdlar += ", ";
                    yoneticiAdlar += secili[i].Ad;
                }

                DialogResult cevap = MessageBox.Show(this,
                    yoneticiAdlar + " kurulumu yönetici izni gerektirir.\n\n" +
                    "OtoKurulum yönetici olarak yeniden başlatılsın mı?",
                    "Yönetici izni gerekli", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (cevap == DialogResult.Yes)
                {
                    string argumanlar = "--secim \"" + AnahtarListesi(secili) + "\" --baslat";
                    if (!Kisayol.Masaustu) argumanlar += " --kisayolsuz";
                    if (!Kisayol.GorevCubugu) argumanlar += " --sabitlemesiz";
                    if (!Varsayilan.Etkin) argumanlar += " --varsayilan-yok";
                    if (Yonetici.YenidenBaslat(argumanlar))
                    {
                        Close();
                        return;
                    }
                    Log.Warn("Yönetici olarak yeniden başlatılamadı; mevcut yetkiyle devam edilecek.");
                }
            }

            KurulumuBaslat(secili);
        }

        private void KurulumuBaslat(List<Paket> secili)
        {
            _calisiyor = true;
            ArayuzDurumu(false);
            _ilerleme.Deger = 0;
            _lblDurum.ForeColor = Theme.Text;
            _lblDurum.Text = "Kurulum başlıyor...";

            _kurulum = new Kurulum(secili);
            _kurulum.Ilerleme += KurulumIlerleme;
            _kurulum.PaketDegisti += PaketDurumuDegisti;

            Thread isci = new Thread(delegate ()
            {
                bool basarili = false;
                try
                {
                    basarili = _kurulum.Baslat();
                }
                catch (Exception ex)
                {
                    Log.Error("Beklenmeyen hata: {0}", ex);
                }
                finally
                {
                    int ok = _kurulum.BasariliSayisi;
                    int hata = _kurulum.HataliSayisi;
                    Sonlandir(basarili, ok, hata);
                }
            });
            isci.IsBackground = true;
            isci.Start();
        }

        private void Sonlandir(bool basarili, int basariliSayisi, int hataliSayisi)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<bool, int, int>(Sonlandir), basarili, basariliSayisi, hataliSayisi); }
                catch { }
                return;
            }

            _calisiyor = false;
            ArayuzDurumu(true);

            if (basarili)
            {
                _lblDurum.ForeColor = Theme.Good;
                _lblDurum.Text = string.Format("Tamamlandı — {0} uygulama kuruldu.", basariliSayisi);
            }
            else if (basariliSayisi == 0 && hataliSayisi == 0)
            {
                _lblDurum.ForeColor = Theme.Warn;
                _lblDurum.Text = "Kurulum başlatılamadı (başka bir kurulum sürüyor olabilir). Günlüğe bak.";
            }
            else
            {
                _lblDurum.ForeColor = hataliSayisi > 0 ? Theme.Danger : Theme.Warn;
                _lblDurum.Text = string.Format(
                    "Bitti — başarılı: {0}, başarısız: {1}. Ayrıntılar günlükte.",
                    basariliSayisi, hataliSayisi);
            }
        }

        private void KurulumIlerleme(int yuzde, string metin)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<int, string>(KurulumIlerleme), yuzde, metin); }
                catch { }
                return;
            }
            _ilerleme.Deger = yuzde;
            _lblDurum.Text = metin;
        }

        private void PaketDurumuDegisti(Paket p)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<Paket>(PaketDurumuDegisti), p); }
                catch { }
                return;
            }
            int indeks = _paketler.IndexOf(p);
            if (indeks >= 0) SatiriGuncelle(indeks);
        }

        // ---------------------------------------------------------------- günlük

        private void GunlugeEkle(string satir)
        {
            if (_txtLog == null) return;

            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(GunlugeEkle), satir); }
                catch { }
                return;
            }

            Color renk;
            if (satir.IndexOf("[HATA ]") >= 0) renk = Color.FromArgb(248, 113, 113);
            else if (satir.IndexOf("[UYARI]") >= 0) renk = Theme.Warn;
            else if (satir.IndexOf("[=====]") >= 0) renk = Color.FromArgb(147, 197, 253);
            else if (satir.IndexOf("[BILGI]") >= 0) renk = Color.FromArgb(203, 213, 225);
            else renk = Color.FromArgb(130, 138, 148);

            try
            {
                // Lines özelliği her çağrıda tüm metni diziye kopyalar; satır sayısı ucuz yoldan alınır.
                if (_txtLog.GetLineFromCharIndex(_txtLog.TextLength) > 800) _txtLog.Clear();

                _txtLog.SelectionStart = _txtLog.TextLength;
                _txtLog.SelectionLength = 0;
                _txtLog.SelectionColor = renk;
                _txtLog.AppendText(satir + Environment.NewLine);
                _txtLog.SelectionStart = _txtLog.TextLength;
                _txtLog.ScrollToCaret();
            }
            catch { }
        }

        private void GunlukAc()
        {
            try
            {
                string yol = Log.LogFilePath;
                if (!File.Exists(yol)) Log.Info("Günlük dosyası oluşturuldu.");
                Process.Start("notepad.exe", "\"" + yol + "\"");
            }
            catch (Exception ex)
            {
                Log.Warn("Günlük dosyası açılamadı: {0}", ex.Message);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_calisiyor)
            {
                DialogResult cevap = MessageBox.Show(this,
                    "Kurulum sürüyor. Kapatırsan işlem yarıda kalır.\n\nYine de kapatılsın mı?",
                    "OtoKurulum", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                if (cevap != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                if (_kurulum != null) _kurulum.IptalEt();
            }

            base.OnFormClosing(e);
        }
    }
}

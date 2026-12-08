#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""OtoKurulum Linux GUI.

Mevcut DEB/RPM bash motorunu (linux/deb|rpm/otokurulum-*.sh) arka planda çalıştırır;
uygulama seçimi, kurulum seçenekleri, canlı günlük ve kurulu durumlarını gösterir.
Yönetici gereken adımlarda sudo, SUDO_ASKPASS üzerinden grafik parola penceresi kullanır.
"""

import os
import queue
import shutil
import signal
import subprocess
import sys
import threading
import tkinter as tk
import tkinter.font as tkfont
from pathlib import Path
from tkinter import messagebox, simpledialog, ttk

LINUX_DIR = Path(__file__).resolve().parent

RENK = {
    "arka": "#0f172a",
    "kart": "#1e293b",
    "kenar": "#334155",
    "metin": "#e2e8f0",
    "soluk": "#94a3b8",
    "vurgu": "#3b82f6",
    "vurgu2": "#2563eb",
    "yesil": "#22c55e",
    "sari": "#f59e0b",
    "kirmizi": "#ef4444",
    "log": "#0b1220",
}


# --------------------------------------------------------------------- yardımcı

def os_bilgisi():
    bilgi = {}
    try:
        for satir in Path("/etc/os-release").read_text(encoding="utf-8", errors="replace").splitlines():
            if "=" in satir:
                anahtar, deger = satir.split("=", 1)
                bilgi[anahtar.strip()] = deger.strip().strip('"').strip("'")
    except OSError:
        pass
    return bilgi


def aile_bul():
    """DEB mi RPM mi? /etc/os-release ve paket yöneticilerine bak."""
    bilgi = os_bilgisi()
    kimlik = (bilgi.get("ID", "") + " " + bilgi.get("ID_LIKE", "")).lower()
    if "debian" in kimlik or "ubuntu" in kimlik:
        return "deb"
    if any(x in kimlik for x in ("fedora", "rhel", "centos", "rocky", "almalinux")):
        return "rpm"
    if shutil.which("apt-get"):
        return "deb"
    if shutil.which("dnf"):
        return "rpm"
    return None


def askpass_calistir():
    """sudo -A tarafından çağrılır: parolayı grafik pencerede sor, stdout'a yaz."""
    kok = tk.Tk(className="OtoKurulum")
    kok.withdraw()
    kok.attributes("-topmost", True)
    try:
        parola = simpledialog.askstring(
            "OtoKurulum — yönetici izni",
            "sudo parolası:",
            show="*",
            parent=kok,
        )
    finally:
        kok.destroy()
    if parola is None:
        return 1
    sys.stdout.write(parola + "\n")
    sys.stdout.flush()
    return 0


# ------------------------------------------------------------------------- GUI

class Arayuz:
    def __init__(self, kok, aile):
        self.kok = kok
        self.aile = aile
        self.betik = LINUX_DIR / aile / ("otokurulum-%s.sh" % aile)
        self.kuyruk = queue.Queue()
        self.proc = None
        self.calisiyor = False
        self.paketler = []
        self.durum_etiketleri = {}
        self.askpass = self._askpass_hazirla()

        self.kok.title("OtoKurulum — Linux")
        self.kok.geometry("940x780")
        self.kok.minsize(820, 680)
        self.kok.configure(bg=RENK["arka"])
        self.kok.protocol("WM_DELETE_WINDOW", self._kapatmayi_dene)

        self._stil()
        self._ikon()
        self._katalog_oku()
        self._ui_kur()
        self._log("OtoKurulum Linux GUI hazır.", "baslik")
        self._log("Paket ailesi: %s · betik: %s" % (self.aile, self.betik), "bilgi")
        if not self.askpass:
            self._log("SUDO_ASKPASS hazırlanamadı; sudo parolası sorulamayabilir.", "uyari")
        self.kok.after(100, self._kuyruk_isle)
        self.durum_yenile()

    # ---------------------------------------------------------------- hazırlık

    def _stil(self):
        varsayilan = tkfont.nametofont("TkDefaultFont")
        varsayilan.configure(size=10)
        self.baslik_font = (varsayilan.actual("family"), 18, "bold")
        self.alt_font = (varsayilan.actual("family"), 10)
        self.satir_font = (varsayilan.actual("family"), 10, "bold")

        stil = ttk.Style(self.kok)
        try:
            stil.theme_use("clam")
        except tk.TclError:
            pass
        stil.configure("TButton", padding=(10, 7), font=self.alt_font)
        stil.configure(
            "Accent.TButton",
            background=RENK["vurgu"],
            foreground="#ffffff",
            borderwidth=0,
            padding=(14, 9),
            font=(varsayilan.actual("family"), 11, "bold"),
        )
        stil.map(
            "Accent.TButton",
            background=[("active", RENK["vurgu2"]), ("disabled", "#334155")],
            foreground=[("disabled", "#94a3b8")],
        )
        stil.configure(
            "Danger.TButton",
            background="#7f1d1d",
            foreground="#fecaca",
            borderwidth=0,
        )
        stil.map("Danger.TButton", background=[("active", "#991b1b"), ("disabled", "#334155")])
        stil.configure("TProgressbar", troughcolor=RENK["kart"], background=RENK["vurgu"])
        stil.configure("TScrollbar", background=RENK["kenar"], troughcolor=RENK["kart"], borderwidth=0)

    def _ikon(self):
        simge = LINUX_DIR / "otokurulum.png"
        if simge.exists():
            try:
                self._simge = tk.PhotoImage(file=str(simge))
                self.kok.iconphoto(True, self._simge)
            except tk.TclError:
                pass

    def _askpass_hazirla(self):
        try:
            kok = Path(os.environ.get("XDG_CACHE_HOME") or (Path.home() / ".cache"))
            klasor = kok / "otokurulum"
            klasor.mkdir(parents=True, exist_ok=True)
            dosya = klasor / "askpass.sh"
            dosya.write_text(
                '#!/bin/sh\nexec "%s" "%s" --askpass\n' % (sys.executable, Path(__file__).resolve()),
                encoding="utf-8",
            )
            dosya.chmod(0o700)
            return str(dosya)
        except OSError:
            return None

    def _katalog_oku(self):
        try:
            cikti = subprocess.check_output(
                ["bash", str(self.betik), "--katalog"],
                cwd=str(LINUX_DIR),
                text=True,
                encoding="utf-8",
                errors="replace",
                stderr=subprocess.PIPE,
                timeout=30,
            )
        except (OSError, subprocess.SubprocessError) as hata:
            messagebox.showerror("OtoKurulum", "Uygulama kataloğu okunamadı:\n%s" % hata)
            raise SystemExit(1)

        for satir in cikti.splitlines():
            parcalar = satir.split("\t")
            if len(parcalar) >= 3:
                self.paketler.append(
                    {
                        "anahtar": parcalar[0],
                        "ad": parcalar[1],
                        "aciklama": parcalar[2],
                        "secili": tk.BooleanVar(value=True),
                        "durum": None,
                    }
                )
        if not self.paketler:
            messagebox.showerror("OtoKurulum", "Katalog boş döndü.")
            raise SystemExit(1)

    # ------------------------------------------------------------------- arayüz

    def _ui_kur(self):
        ust = tk.Frame(self.kok, bg=RENK["arka"])
        ust.pack(fill="x", padx=20, pady=(16, 4))

        tk.Label(
            ust,
            text="OtoKurulum",
            bg=RENK["arka"],
            fg=RENK["metin"],
            font=self.baslik_font,
            anchor="w",
        ).pack(side="left")

        rozet = tk.Label(
            ust,
            text=("DEB · apt" if self.aile == "deb" else "RPM · dnf"),
            bg=RENK["kart"],
            fg=RENK["vurgu"],
            padx=10,
            pady=3,
            font=(self.alt_font[0], 9, "bold"),
        )
        rozet.pack(side="right")

        tk.Label(
            self.kok,
            text="Seçtiğin uygulamaları tek tıkla kurar; indirmeler HTTPS + SHA-256 / GPG ile doğrulanır.",
            bg=RENK["arka"],
            fg=RENK["soluk"],
            anchor="w",
            font=self.alt_font,
        ).pack(fill="x", padx=22, pady=(0, 8))

        # Kaydırılabilir uygulama listesi
        dis = tk.Frame(self.kok, bg=RENK["kart"], highlightthickness=1, highlightbackground=RENK["kenar"])
        dis.pack(fill="both", expand=True, padx=18, pady=(0, 6))

        kanvas = tk.Canvas(dis, bg=RENK["kart"], highlightthickness=0, bd=0)
        kaydir = ttk.Scrollbar(dis, orient="vertical", command=kanvas.yview)
        ic = tk.Frame(kanvas, bg=RENK["kart"])

        ic.bind("<Configure>", lambda e: kanvas.configure(scrollregion=kanvas.bbox("all")))
        pencere = kanvas.create_window((0, 0), window=ic, anchor="nw")
        kanvas.bind("<Configure>", lambda e: kanvas.itemconfigure(pencere, width=e.width))
        kanvas.configure(yscrollcommand=kaydir.set)
        kanvas.pack(side="left", fill="both", expand=True)
        kaydir.pack(side="right", fill="y")

        for i, paket in enumerate(self.paketler):
            self._satir(ic, paket, i)

        # Seçenekler
        secenek = tk.Frame(self.kok, bg=RENK["arka"])
        secenek.pack(fill="x", padx=20, pady=(2, 4))

        self.v_masaustu = tk.BooleanVar(value=True)
        self.v_dock = tk.BooleanVar(value=True)
        self.v_varsayilan = tk.BooleanVar(value=True)
        self.v_kuru = tk.BooleanVar(value=False)

        for metin, degisken in (
            ("Masaüstü kısayolu oluştur", self.v_masaustu),
            ("Dock'a sabitle", self.v_dock),
            ("Firefox Dev Edition varsayılan tarayıcı", self.v_varsayilan),
            ("Kuru çalıştırma (değişiklik yapma)", self.v_kuru),
        ):
            tk.Checkbutton(
                secenek,
                text=metin,
                variable=degisken,
                bg=RENK["arka"],
                fg=RENK["metin"],
                activebackground=RENK["arka"],
                activeforeground=RENK["metin"],
                selectcolor=RENK["log"],
                highlightthickness=0,
                bd=0,
                font=self.alt_font,
            ).pack(side="left", padx=(0, 18))

        # Düğmeler
        dugmeler = tk.Frame(self.kok, bg=RENK["arka"])
        dugmeler.pack(fill="x", padx=20, pady=(4, 8))

        self.btn_tumu = ttk.Button(dugmeler, text="Tümünü seç", command=lambda: self._tumunu(True))
        self.btn_tumu.pack(side="left")
        self.btn_temizle = ttk.Button(dugmeler, text="Seçimi temizle", command=lambda: self._tumunu(False))
        self.btn_temizle.pack(side="left", padx=(8, 0))
        self.btn_yenile = ttk.Button(dugmeler, text="Durumları yenile", command=self.durum_yenile)
        self.btn_yenile.pack(side="left", padx=(8, 0))

        self.btn_durdur = ttk.Button(
            dugmeler, text="Durdur", command=self.durdur, style="Danger.TButton", state="disabled"
        )
        self.btn_durdur.pack(side="right", padx=(8, 0))
        self.btn_kur = ttk.Button(
            dugmeler, text="SEÇİLENLERİ KUR", command=self.kur, style="Accent.TButton"
        )
        self.btn_kur.pack(side="right")

        # Günlük
        logcerceve = tk.Frame(self.kok, bg=RENK["kart"], highlightthickness=1, highlightbackground=RENK["kenar"])
        logcerceve.pack(fill="both", expand=True, padx=18, pady=(0, 6))

        self.log = tk.Text(
            logcerceve,
            height=10,
            bg=RENK["log"],
            fg=RENK["metin"],
            insertbackground=RENK["metin"],
            relief="flat",
            bd=0,
            wrap="word",
            state="disabled",
            font=("TkFixedFont", 9),
            padx=10,
            pady=8,
        )
        logkaydir = ttk.Scrollbar(logcerceve, orient="vertical", command=self.log.yview)
        self.log.configure(yscrollcommand=logkaydir.set)
        self.log.pack(side="left", fill="both", expand=True)
        logkaydir.pack(side="right", fill="y")
        self.log.tag_configure("hata", foreground=RENK["kirmizi"])
        self.log.tag_configure("uyari", foreground=RENK["sari"])
        self.log.tag_configure("baslik", foreground="#93c5fd")
        self.log.tag_configure("ok", foreground=RENK["yesil"])
        self.log.tag_configure("bilgi", foreground="#cbd5e1")

        # Alt durum çubuğu
        alt = tk.Frame(self.kok, bg=RENK["arka"])
        alt.pack(fill="x", padx=20, pady=(0, 12))

        self.durum_yazi = tk.Label(
            alt, text="Hazır.", bg=RENK["arka"], fg=RENK["soluk"], anchor="w", font=self.alt_font
        )
        self.durum_yazi.pack(side="left")
        self.ilerleme = ttk.Progressbar(alt, mode="indeterminate", length=180)
        self.ilerleme.pack(side="right")

    def _satir(self, ebeveyn, paket, indeks):
        satir = tk.Frame(ebeveyn, bg=RENK["kart"])
        satir.pack(fill="x", padx=8, pady=(6 if indeks == 0 else 2, 2))
        if indeks:
            tk.Frame(ebeveyn, bg=RENK["kenar"], height=1).pack(fill="x", padx=10)

        sol = tk.Frame(satir, bg=RENK["kart"])
        sol.pack(side="left", fill="x", expand=True)

        tk.Checkbutton(
            sol,
            text=paket["ad"],
            variable=paket["secili"],
            bg=RENK["kart"],
            fg=RENK["metin"],
            activebackground=RENK["kart"],
            activeforeground=RENK["metin"],
            selectcolor=RENK["log"],
            highlightthickness=0,
            bd=0,
            anchor="w",
            font=self.satir_font,
        ).pack(anchor="w")

        tk.Label(
            sol,
            text=paket["aciklama"],
            bg=RENK["kart"],
            fg=RENK["soluk"],
            anchor="w",
            font=(self.alt_font[0], 9),
        ).pack(anchor="w", padx=(24, 0))

        durum = tk.Label(
            satir,
            text="kontrol ediliyor...",
            bg=RENK["kart"],
            fg=RENK["soluk"],
            font=(self.alt_font[0], 9),
            padx=8,
        )
        durum.pack(side="right")
        paket["durum"] = durum

    # ------------------------------------------------------------------ eylemler

    def _tumunu(self, deger):
        for paket in self.paketler:
            paket["secili"].set(deger)

    def _temizle_log(self):
        self.log.configure(state="normal")
        self.log.delete("1.0", "end")
        self.log.configure(state="disabled")

    def _log(self, metin, etiket="bilgi"):
        self.log.configure(state="normal")
        self.log.insert("end", metin + "\n", etiket)
        self.log.see("end")
        self.log.configure(state="disabled")

    def _log_satir(self, satir):
        if "[HATA ]" in satir:
            etiket = "hata"
        elif "[UYARI]" in satir:
            etiket = "uyari"
        elif "[=====]" in satir:
            etiket = "baslik"
        elif "tamamlandı" in satir or "başarılı" in satir.lower():
            etiket = "ok"
        else:
            etiket = "bilgi"
        self._log(satir, etiket)

    def _komut(self, secili):
        komut = ["bash", str(self.betik)]
        if self.v_kuru.get():
            komut.append("--kuru")
        komut += ["--sec", ",".join(secili)]
        if not self.v_masaustu.get():
            komut.append("--kisayolsuz")
        if not self.v_dock.get():
            komut.append("--sabitlemesiz")
        if not self.v_varsayilan.get():
            komut.append("--varsayilan-yok")
        return komut

    def kur(self):
        if self.calisiyor:
            return
        secili = [p["anahtar"] for p in self.paketler if p["secili"].get()]
        if not secili:
            messagebox.showwarning("OtoKurulum", "Hiç uygulama seçilmedi.")
            return

        kuru = self.v_kuru.get()
        soru = "%d uygulama %s.\n\nDevam edilsin mi?" % (
            len(secili),
            "için plan gösterilecek (değişiklik yapılmaz)" if kuru else "kurulacak",
        )
        if not messagebox.askyesno("OtoKurulum", soru):
            return

        komut = self._komut(secili)
        ortam = os.environ.copy()
        if self.askpass:
            ortam["SUDO_ASKPASS"] = self.askpass

        self._temizle_log()
        self._log("Çalıştırılıyor: %s" % " ".join(komut), "baslik")
        self.durum_yazi.configure(text="Kurulum sürüyor..." if not kuru else "Kuru çalıştırma...")
        self.ilerleme.start(12)
        self.calisiyor = True
        self._dugmeler()

        try:
            self.proc = subprocess.Popen(
                komut,
                cwd=str(LINUX_DIR),
                stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,
                text=True,
                encoding="utf-8",
                errors="replace",
                bufsize=1,
                env=ortam,
                start_new_session=True,
            )
        except OSError as hata:
            self.calisiyor = False
            self.proc = None
            self.ilerleme.stop()
            self._dugmeler()
            self.durum_yazi.configure(text="Başlatılamadı.")
            self._log("HATA: %s" % hata, "hata")
            messagebox.showerror("OtoKurulum", "Betik başlatılamadı:\n%s" % hata)
            return

        threading.Thread(target=self._oku, daemon=True).start()

    def _oku(self):
        rc = 1
        try:
            if self.proc and self.proc.stdout:
                for satir in self.proc.stdout:
                    self.kuyruk.put(("satir", satir.rstrip("\n")))
                rc = self.proc.wait()
        except Exception as hata:  # noqa: BLE001 - kullanıcıya gösterilir
            self.kuyruk.put(("hata", str(hata)))
        self.kuyruk.put(("bitti", rc))

    def _kuyruk_isle(self):
        while True:
            try:
                tur, veri = self.kuyruk.get_nowait()
            except queue.Empty:
                break
            if tur == "satir":
                self._log_satir(veri)
            elif tur == "durum":
                self._durum_uygula(veri)
            elif tur == "hata":
                self._log("HATA: %s" % veri, "hata")
            elif tur == "bitti":
                self._bitti(veri)
        self.kok.after(100, self._kuyruk_isle)

    def _bitti(self, rc):
        self.calisiyor = False
        self.proc = None
        self.ilerleme.stop()
        self._dugmeler()
        if rc == 0:
            self.durum_yazi.configure(text="Tamamlandı.")
            self._log("İşlem tamamlandı (çıkış kodu 0).", "ok")
        else:
            self.durum_yazi.configure(text="Bazı adımlar başarısız (kod %s)." % rc)
            self._log("İşlem hatalarla bitti (çıkış kodu %s)." % rc, "uyari")
        self.durum_yenile()

    def _dugmeler(self):
        durum = "disabled" if self.calisiyor else "normal"
        self.btn_kur.configure(state=durum)
        self.btn_tumu.configure(state=durum)
        self.btn_temizle.configure(state=durum)
        self.btn_yenile.configure(state=durum)
        self.btn_durdur.configure(state="normal" if self.calisiyor else "disabled")

    def durdur(self):
        if not self.proc or self.proc.poll() is not None:
            return
        self._log("Durdurma isteği gönderildi...", "uyari")
        try:
            os.killpg(os.getpgid(self.proc.pid), signal.SIGTERM)
        except (OSError, ProcessLookupError):
            try:
                self.proc.terminate()
            except OSError:
                pass
        self.kok.after(4000, self._zorla_durdur)

    def _zorla_durdur(self):
        if self.proc and self.proc.poll() is None:
            try:
                os.killpg(os.getpgid(self.proc.pid), signal.SIGKILL)
            except (OSError, ProcessLookupError):
                pass

    # -------------------------------------------------------------------- durum

    def durum_yenile(self):
        if self.calisiyor:
            return
        for paket in self.paketler:
            paket["durum"].configure(text="kontrol ediliyor...", fg=RENK["soluk"])

        def isle():
            try:
                cikti = subprocess.check_output(
                    ["bash", str(self.betik), "--durum-tsv"],
                    cwd=str(LINUX_DIR),
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                    stderr=subprocess.DEVNULL,
                    timeout=45,
                )
                self.kuyruk.put(("durum", cikti))
            except (OSError, subprocess.SubprocessError) as hata:
                self.kuyruk.put(("hata", "durum okunamadı: %s" % hata))

        threading.Thread(target=isle, daemon=True).start()

    def _durum_uygula(self, cikti):
        durumlar = {}
        for satir in cikti.splitlines():
            parcalar = satir.split("\t")
            if len(parcalar) >= 2:
                durumlar[parcalar[0]] = parcalar[1]
        for paket in self.paketler:
            deger = durumlar.get(paket["anahtar"], "")
            if deger == "kurulu":
                paket["durum"].configure(text="● kurulu", fg=RENK["yesil"])
            elif deger == "kurulu-degil":
                paket["durum"].configure(text="○ kurulu değil", fg=RENK["soluk"])
            else:
                paket["durum"].configure(text="bilinmiyor", fg=RENK["sari"])

    def _kapatmayi_dene(self):
        if self.calisiyor:
            if not messagebox.askyesno("OtoKurulum", "Kurulum sürüyor. Yine de kapatılsın mı?"):
                return
            self.durdur()
        self.kok.destroy()


def main():
    if "--askpass" in sys.argv[1:]:
        return askpass_calistir()

    if os.geteuid() == 0:
        mesaj = "Bu arayüzü normal kullanıcı olarak çalıştırın; sudo gerektiğinde sorulur."
        print(mesaj, file=sys.stderr)
        try:
            kok = tk.Tk()
            kok.withdraw()
            messagebox.showerror("OtoKurulum", mesaj)
            kok.destroy()
        except tk.TclError:
            pass
        return 1

    aile = aile_bul()
    if aile is None:
        mesaj = "Desteklenmeyen dağıtım: apt (DEB) veya dnf (RPM) bulunamadı."
        print(mesaj, file=sys.stderr)
        try:
            kok = tk.Tk()
            kok.withdraw()
            messagebox.showerror("OtoKurulum", mesaj)
            kok.destroy()
        except tk.TclError:
            pass
        return 1

    try:
        kok = tk.Tk(className="OtoKurulum")
    except tk.TclError as hata:
        print("Grafik ortam açılamadı: %s" % hata, file=sys.stderr)
        print("Masaüstü oturumunda çalıştırın veya konsol sürümünü kullanın.", file=sys.stderr)
        return 1

    Arayuz(kok, aile)
    kok.mainloop()
    return 0


if __name__ == "__main__":
    sys.exit(main())

# Huawei Switch Manager .NET 10 v0.3

Düzeltmeler:
- Tam koyu ComboBox/Dropdown template.
- Native beyaz title bar kaldırıldı.
- Vektörel switch logosu ve özel başlık barı.
- Bağlanıyor / VLAN okunuyor / PoE okunuyor / uygulanıyor / config kaydediliyor loader overlay.
- Busy sırasında kontroller disable edilmediği için tema kayması önlendi.
- display interface brief açıklama olarak sayaçları parse etmiyor.
- display port vlan header kolonlarına göre parse ediliyor; Port Description Allowed VLANs ile karışmıyor.
- display interface description ile açıklama ayrıca doğrulanıyor.
- display poe power-state ile PoE durumu.
- display poe power ile anlık PoE gücü.
- Port edit ekranında PVID, VLAN, açıklama, PoE ve güç ayrı alanlarda.


## v0.4
- Dropdown popup daha koyu ve daha yüksek kontrastlı.
- Sistem Kontrolleri ekranı eklendi.
- Web Manager read-only kontrolü: display web-manager configuration
- Local user read-only kontrolü: display current-configuration | include local-user
- SNMP read-only kontrolü: display current-configuration | include snmp-agent
- Gerekirse SNMP fallback: display snmp-agent sys-info
- Bu ekran yalnızca okuma yapar; config değişikliği yapmaz.


## v0.5 — Sistem Kontrolleri genişletildi
- Window_Closing re-entrancy düzeltildi. Closing içinde doğrudan Close() çağrılmıyor.
- Çıkış akışı re-entrancy guard + Dispatcher.BeginInvoke ile güvenli kapanıyor.
- Sistem Kontrolleri artık ayrı sekmeler:
  - Genel
  - Aktif Oturumlar
  - Kullanıcılar & AAA
  - Web Manager
  - SSH
  - SNMP
- Aktif bağlantılar: display users
- VTY/console privilege eşleme: display user-interface
- Tanımlı AAA hesapları: display current-configuration configuration aaa
- SSH hesap özellikleri: display ssh user-information
- Web Manager: display web-manager configuration + display web-manager users
- SSH server: display ssh server status
- SNMP:
  - display snmp-agent sys-info
  - display current-configuration | include snmp-agent
  - display snmp-agent community
  - display snmp-agent usm-user
  - display snmp-agent target-host
- SNMP artık running-config satırı yok diye "kapalı" sayılmıyor.
- V600 varsayılan SNMPv3 bilgisi display snmp-agent sys-info üzerinden algılanıyor.


## v0.6 — SNMP Groups / LLDP / MAC Tracking
- SNMPv3 kullanıcıları artık tablo halinde:
  - user
  - group
  - auth
  - privacy
  - state
  - ACL
  - engine ID
- SNMP grupları `display snmp-agent group` ile:
  - security model
  - read/write/notify view
  - ACL
  - storage
- LLDP komşular:
  - local port
  - neighbor device
  - neighbor port
  - management IP
  - chassis ID
  - capabilities
- MAC tablosu `display mac-address`
- MAC / port araması
- Aynı uygulama oturumunda snapshot bazlı MAC port movement tracking
- MAC farklı porta taşınırsa hareket geçmişine event eklenir.
- MAC tracking read-only'dir; switch MAC tablosuna müdahale etmez.


## v0.7 — NOC Foundation
- Switch profilleri LocalApplicationData altında kalıcı.
- Kullanıcı/parola Windows Credential Manager içinde saklanır.
- Uygulama JSON/config dosyalarında parola bulunmaz.
- Stored credential başarısız olursa vault kaydı otomatik silinir ve yeniden giriş istenir.
- Operasyon Merkezi:
  - Health score
  - CPU / memory / uptime
  - ARP + MAC + LLDP cihaz korelasyonu
  - fiziksel port görünümü
  - interface error/CRC health
  - STP
  - Eth-Trunk/LACP
  - security audit
  - running-config
  - local backup
  - config diff
  - audit log
- Config değiştiren işlemler mevcut command preview/onay mekanizmasından geçmeye devam eder.


## v0.8 — Lazy Load / Performance Architecture
- Ana bağlantıda sadece `display interface brief` çalışır.
- VLAN / PoE / description port düzenleme veya ilgili panel açıldığında yüklenir.
- Operasyon Merkezi panel bazlı lazy-load kullanır.
- Sistem Kontrolleri sekme bazlı lazy-load kullanır.
- Read-only sorgular TTL cache ile tekrar kullanılır.
- CPU / MAC gibi hızlı değişen veriler kısa TTL; AAA/config gibi veriler daha uzun TTL kullanır.
- Port Sağlığı 24 ayrı interface sorgusu yerine tek `display interface` çıktısını parse eder.
- Config ekranı otomatik sorgu atmaz; sadece kullanıcı butona bastığında running-config okunur.
- `Bu Paneli Yenile` sadece aktif panel cache'ini bypass ederek yeniler.
- Kayıtlı Windows credential'ını profil silmeden unutma butonu eklendi.
- Config değişikliği sonrası ana read-cache temizlenir.


## v0.8.1 — Ana Port Ekranı Tam Snapshot
- PortsGrid.Items.Refresh() kaldırıldı.
- Port verileri önce local listede birleştiriliyor, sonra ObservableCollection tek snapshot olarak dolduruluyor.
- Bağlantı/yenilemede ana port ekranı eksiksiz yüklenir:
  - Physical / Protocol
  - Link Type
  - PVID
  - Allowed VLANs
  - PoE
  - PoE Power
  - Description
- Port ekranı lazy-load değildir; en önemli ekran olduğu için bağlantıda tamamı okunur.
- Lazy-load yalnızca Operasyon Merkezi ve Sistem Kontrolleri gibi ikincil ekranlarda devam eder.


## v0.9 — Workspace UI
- Sistem Kontrolleri / Genel açılışta otomatik özet yükler.
- Özet sorguları cache'e girer, detay sekmeleri bunları tekrar kullanır.
- Ana ekran yeniden tasarlandı:
  - detaylı port tablosu
  - aynı anda fiziksel switch port görünümü
  - görsel port -> tablo seçimi
  - seçili port hızlı bilgi kartı
  - port düzenleme kısa yolu
  - daha net command bar ve kompakt CLI paneli
- Port ana ekranı full snapshot okumaya devam eder.


## v1.0 — Port Telemetry + Integrated CLI
- Switch ön paneli kartlarında:
  - VLAN/PVID
  - RX rate
  - TX rate
  - MAC count
  - PoE power
- MAC yoğunluğu `display mac-address` üzerinden port bazlı hesaplanır.
- Trafik oranları `display interface` tek sorgusundan parse edilir.
- Uygulama içi CLI terminali eklendi.
- `display`, `ping`, `dir` gibi read-only komutlar doğrudan çalışır.
- Config değiştirebilecek CLI komutları CommandPlan üzerinden mevcut onay mekanizmasına gider.
- CLI doğrudan mevcut SSH session'ını kullanır.

## v1.1 — Release Candidate
- `display memory-usage` yerine önce `display memory` denenir; desteklenmeyen cihazlarda fallback uygulanır.
- Port Sağlığı parserı genişletildi; `display interface` çıktısı kısmi/format farkı içerse bile tüm bilinen portlar listede gösterilir.
- `display interface` için timeout artırıldı.
- Üretim öncesi gereksiz açıklama/not metinleri sadeleştirildi.
- Uygulama ikonu ve pencere/görev çubuğu logosu eklendi.
- Ana arayüze TR/EN dil seçici eklendi.
- CLI, Sistem ve Operasyon pencerelerinde temel dil desteği ve profesyonel metinler güncellendi.


## v1.2 — Switch deletion flow + system language
- Switch deletion no longer requires manually disconnecting the active session.
- If the selected switch is active, deletion asks once, handles unsaved config, disconnects SSH, removes stored credential and deletes the profile.
- Collection changes are guarded so delete does not trigger SelectionChanged and connect to another switch.
- Initial UI language now follows Windows CurrentUICulture:
  - Turkish Windows UI -> TR
  - Other Windows UI languages -> EN
- User can still manually switch TR/EN from the title bar.

# Keçi fabrika işçisi — Storybook

Tamamen üç boyutlu, sabit pozlu karakter. Sprite veya düz görsel değildir.

## Kullanım

- Unity: `Prefabs/GoatFactoryWorker.prefab` dosyasını sahneye sürükleyin. Projenin URP malzemeleri ve koyu konturları hazırdır.
- Oynanabilir örnek: `Assets/Scenes/FactoryIllustratedBlockout.unity` sahnesini açıp Play'e basın. Zemine sol tıklama yürütür, makine ve diğer nesnelere sol tıklama yaklaşıp inceler, sağ tıklama komutu iptal eder. Build Settings başlangıç sahnesi resimli fabrikadır.
- Sahneyi yeniden kurarsanız `Tools > Crew > Install Goat Playable Character` komutu mevcut oyuncuya modeli tekrar bağlar.
- Blender: proje kökündeki `ArtSource/GoatFactoryWorker_Storybook.blend` dosyasını açın. Etkin sahne `Goat Worker - Storybook` olur. Önceki model karşılaştırma için ayrı `Scene` sahnesinde korunmuştur.
- Diğer 3D araçlar: `Models/GoatFactoryWorker.fbx` yalnızca karakter geometrisini içerir. Blender önizleme zemini ve kameraları FBX'e eklenmemiştir.
- Malzemeleri ve prefabı yeniden oluşturmak için Unity menüsü: `Tools > Crew > Build Goat Worker Prefab`.

## Görünüm

Hardal yelek, soluk gömlek, mavi gri pantolon, deri kemer ve alet kesesi; yatay göz bebekleri, uzun burun, kıvrık boynuzlar ve keçi sakalı. Yüzeyler iki düz renk bandıyla gölgelenir. Dokulara veya UV yerleşimine ihtiyaç duymaz.

Unity prefabında geometriler malzemeye göre birleştirilmiştir. Kontur ayrı bir ters yüzey shader'ıyla çizilir. FBX ve Blender kaynakları, sonraki modelleme ve rig çalışmaları için ayrı parçaları korur. Görünüm URP için hazırlanmıştır; Built-in veya HDRP'ye geçişte shader uyarlaması gerekir. FBX tek başına özel toon shader'ını taşımaz; aynı görünüm için verilen prefab ve malzemeleri kullanın.

Baş-boyun-kulaklar ve iki boynuz birlikte tek bağlantılı, kapalı yüzeydir. Boynuz kökleri kafanın içine uzatılıp kaynaklanmış, birleşim yerleri yumuşatılmıştır. Gömlek-omuzlar, iki el-ön kol ve pantolon-kalça bölgeleri de kendi içlerinde bağlantılıdır. Yaka gerçek gövde yüzeyine oturtulmuştur. Bileklerde daha ince kontur kullanılır; Unity kontur meshinin vertex renklerindeki alfa bu kalınlık farkını taşır.

Baş meshindeki `InkWeight` renk özniteliğinin alfa kanalı, boynuz köklerinde konturu kademeli inceltir. Blender kontur yüzeyi ve Unity kurulum betiği bu ağırlıkları kullanır; FBX'teki vertex renklerini koruyun.

## Ölçü ve kapsam

- Dünya birimi metre; boynuzlar dahil yükseklik 2,15 m; kök ayak hizasındadır.
- Oyun sahnesindeki görsel 1,18 ölçekle yaklaşık 2,54 m görünür; NavMesh Agent yüksekliği buna göre ayarlanmıştır. Resimli sahnenin kamerası 10,3 ortografik boyuttadır.
- Ortografik portre kamerası ve gerçek izometrik kamera Blender dosyasında bulunur.
- Kaynak modelde rig, skin ağırlıkları ve eklemli animasyon bulunmaz. Görsel prefaba collider eklenmemiştir; oyun sahnesindeki NavMesh Agent hareketi ve çarpışma alanını yönetir.
- Oyun sahnesindeki `GoatWorkerVisualMotion` yürürken tüm modeli hafifçe hareket ettirir. Eklemli yürüyüş animasyonu için ileride rig gerekir; tıkla-yürü kontrolü ve NavMesh Agent oyuncu kökünde bulunur.
- `ArtSource/Archive/GoatFactoryWorker_BeforeStorybook.blend` önceki açık sahnenin yedeğidir.
- `ArtSource/BuildStorybookGoat.py` yeni modelin oluşturma kaynağıdır. `CreateGoatWorker.py` önceki sürümün betiğidir.
- `ArtSource/RefineGoatJunctions.py` birleşim düzeltmelerini uygular; yeni oluşturma betiği bu adımı otomatik çağırır.
- `ArtSource/RefineGoatHorns.py` boynuz köklerini başa kaynaklar; oluşturma betiği bu adımı da otomatik çağırır. Önceki kaynak `ArtSource/Archive/GoatFactoryWorker_BeforeHornFix.blend` dosyasında korunur.

## Kontrol çıktıları

- `Models/GoatFactoryWorker_Preview.png`: Blender portre renderı.
- `ArtSource/GoatFactoryWorker_Isometric.png`: izometrik render.
- `ArtSource/GoatFactoryWorker_HornDetail.png`: boynuz birleşimlerinin yakın plan renderı.
- `ArtSource/GoatFactoryWorker_UnityPreview.png`: Unity shader ve içe aktarım önizlemesi.
- `ArtSource/StorybookUnityImport.txt`: Unity içe aktarım, boyut ve shader kontrol sonucu.

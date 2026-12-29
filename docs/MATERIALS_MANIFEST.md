# MATERIALS_MANIFEST — materiali originali

Cartella dedicata: `original-materials/` (binari presenti in locale, esclusi da Git).

| Proprietà | APK | ZIP nightly |
|---|---|---|
| Nome file | `Echo_4.1.2_Expressive.apk` | `echo-nightly-4.1.2.854_6267687-854-.zip` |
| Origine | Drive folder `1PJfd7rUMmWGYId1A0Hql7Gh_ByMb78c-`, id `1r-aD9vdE6Llux09e6X7VuBkSFsqe_iXb` | id `1YiEMEpitMiAlUx7NlUJOcMd1Q94xa5sK` |
| Dimensione | 9.817.202 byte | 1.178.597 byte |
| SHA-256 | `38b065299ea103a4dd01ae1709ff2c582e728a45ce81d9aeee676a1d765e16cd` | `ceb003436daeffcb7435134335279b3704aa4462f520e813f88da4992a72d917` |
| Modifica su Drive | 2026-12-03T17:42:15Z | 2026-12-29T15:55:32Z |
| Entry ZIP | 1.876 | 835 (311 `.kt`, 322 `.xml`) |

Analisi eseguita in sandbox Linux: Androguard 4.1.4 in `.venv/` locale
(Python 3.11). Nessun JDK disponibile ⇒ JADX/APKTool/Baksmali/aapt2/Ghidra
**non eseguiti**; il ZIP nightly contiene il sorgente Kotlin corrispondente
(stessa revision `626768779a7a13b22ce3067e320c906f7d52737f` in
`META-INF/version-control-info.textproto` dell'APK), usato come fonte
primaria per codice/risorse, con verifica incrociata sui DEX dell'APK.
Reverse engineering dinamico (emulatore): non disponibile in sandbox.

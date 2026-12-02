# Fish Audio Studio

Application de synthèse vocale (TTS), montage multi-voix, mixage audio et doublage vidéo basée sur l'API **Fish Audio** (modèle gratuit par défaut : `s2.1-pro-free`).

Disponible en **deux versions** compatibles via `voices.json` :
1. **Desktop Windows** : C# / .NET 8 WinForms (`FishAudioStudio.csproj`).
2. **Portable Navigateur** : HTML / CSS / JS sans installation (`web/index.html`).

---

## Démarrage rapide

### 1. Version Desktop (C# .NET 8)
Prérequis : SDK / Runtime **.NET 8 Desktop (Windows)**.
```powershell
dotnet run --project FishAudioStudio.csproj
```

### 2. Version Web Portable (`web/`)
Ouvrez simplement `web/index.html` dans Chrome, Edge ou Firefox.
> **Note CORS** : si votre navigateur bloque les requêtes directes vers `https://api.fish.audio/v1/tts`, indiquez un proxy CORS local dans **Paramètres API → Endpoint / Proxy** ou utilisez la version Desktop C#.

---

## Configuration initiale

1. Renseignez votre **clé API Fish Audio** dans la barre de paramètres (stockée localement dans `config.json` en C#, ou dans `localStorage` sur le Web).
2. Vérifiez que le modèle est bien sur **`s2.1-pro-free`** (gratuit).
3. Ajoutez vos voix dans l'onglet **Bibliothèque de Voix** avec leur `reference_id` Fish Audio (`voices.json`).

---

## Fonctionnement des onglets

- **1. Bibliothèque de Voix** : ajout, édition, suppression, test audio immédiat et import/export `voices.json`.
- **2. Narration** : synthèse de texte simple ou long (découpe automatique par phrases), insertion de balises d'émotion (`[excited]`, `[chuckle]`, `[whisper]`, etc.), normalisation (`-1 dB`) et ajout de musique de fond (BGM).
- **3. Studio Discussion** : import de script brut (`NomVoix: Texte`), grille de répliques avec silence réglable (`ms`), appels API séquentiels et fusion audio en `.wav` ou `.mp3`.
- **4. Doublage Vidéo** :
  - Chargez une vidéo, placez vos répliques horodatées (capture de timecode sur le Web), réglez le volume de la piste originale (`0%` pour remplacer totalement les voix) et générez la piste doublée.
  - **Export vidéo** : `.webm` natif dans le navigateur ; `.mp4` en C# via `ffmpeg.exe` (si présent sur le `PATH` ou sélectionné manuellement).
- **5. Lab Audio & Effets *(version Web)*** : visualisation de la forme d'onde, préréglages DSP (*Podcast*, *Chaude*, *Radio*, *Cinéma*), égaliseur 3 bandes, vitesse, réverbération, compresseur, découpe des silences et mixage BGM.

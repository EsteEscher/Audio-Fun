(() => {
  "use strict";

  const DEFAULT_MODEL = "s2.1-pro-free";
  const FISH_API_URL = "https://api.fish.audio/v1/tts";
  const LOCAL_PROXY_URL = "http://127.0.0.1:8765/api/tts";
  const IS_LOCAL_SERVER =
    window.location.protocol.startsWith("http") &&
    (window.location.hostname === "127.0.0.1" || window.location.hostname === "localhost");
  const DEFAULT_ENDPOINT = IS_LOCAL_SERVER ? "/api/tts" : FISH_API_URL;
  const STORAGE_CONFIG_KEY = "fish_audio_studio_config_v1";
  const STORAGE_VOICES_KEY = "fish_audio_studio_voices_v1";
  const STORAGE_THEME_KEY = "fish_audio_studio_theme_v1";
  const EMOTION_TAGS = [
    "[excited]",
    "[sad]",
    "[chuckle]",
    "[whisper]",
    "[angry]",
    "[laugh]",
    "[sigh]",
    "[pause]"
  ];

  // --- Etat applicatif ---
  let config = loadConfig();
  let voices = loadVoices();
  let dialogueRows = [];
  let sessionHistory = [];

  let narrationBlob = null;
  let narrationFormat = "wav";
  let narrationUrl = null;

  let dialogueBlob = null;
  let dialogueUrl = null;
  let voiceTestUrl = null;

  // Etat Doublage Vidéo
  let videoObjectUrl = null;
  let videoFile = null;
  let dubCues = [];
  let dubAudioBlob = null;
  let dubAudioBuffer = null;
  let dubPreviewAudio = null;

  // Etat Lab Audio DSP
  let labSourceBuffer = null;
  let labSourceLabel = "";
  let labBgmBuffer = null;
  let labMasterBlob = null;
  let labMasterUrl = null;

  let activeAbortController = null;

  // --- Sélecteurs DOM ---
  const el = {
    apiKey: document.getElementById("apiKey"),
    btnToggleKey: document.getElementById("btnToggleKey"),
    modelSelect: document.getElementById("modelSelect"),
    endpointUrl: document.getElementById("endpointUrl"),
    btnSaveConfig: document.getElementById("btnSaveConfig"),
    modelBadge: document.getElementById("modelBadge"),
    apiKeyStatusPill: document.getElementById("apiKeyStatusPill"),
    btnToggleSettings: document.getElementById("btnToggleSettings"),
    settingsDrawer: document.getElementById("settingsDrawer"),
    btnToggleTheme: document.getElementById("btnToggleTheme"),
    themeIcon: document.getElementById("themeIcon"),
    welcomeBanner: document.getElementById("welcomeBanner"),
    btnOpenSettingsFromBanner: document.getElementById("btnOpenSettingsFromBanner"),

    tabBtns: document.querySelectorAll(".tab-btn"),
    tabPanels: document.querySelectorAll(".tab-panel"),
    btnExportJson: document.getElementById("btnExportJson"),
    inputImportVoices: document.getElementById("inputImportVoices"),

    // Onglet 1 : Voix
    voicesTableBody: document.getElementById("voicesTableBody"),
    voicesCount: document.getElementById("voicesCount"),
    voiceFormTitle: document.getElementById("voiceFormTitle"),
    voiceForm: document.getElementById("voiceForm"),
    editingVoiceId: document.getElementById("editingVoiceId"),
    voiceName: document.getElementById("voiceName"),
    voiceStyle: document.getElementById("voiceStyle"),
    voiceRefId: document.getElementById("voiceRefId"),
    btnClearVoiceForm: document.getElementById("btnClearVoiceForm"),
    voiceTestPhrase: document.getElementById("voiceTestPhrase"),
    btnTestVoice: document.getElementById("btnTestVoice"),
    voiceTestAudio: document.getElementById("voiceTestAudio"),
    voiceStatus: document.getElementById("voiceStatus"),

    // Onglet 2 : Narration
    chkNarrationSplitLong: document.getElementById("chkNarrationSplitLong"),
    narrationVoiceSelect: document.getElementById("narrationVoiceSelect"),
    narrationRefId: document.getElementById("narrationRefId"),
    narrationFormat: document.getElementById("narrationFormat"),
    narrationEmotionBtns: document.getElementById("narrationEmotionBtns"),
    narrationText: document.getElementById("narrationText"),
    narrationCharCount: document.getElementById("narrationCharCount"),
    btnNarrationGenerate: document.getElementById("btnNarrationGenerate"),
    btnNarrationCancel: document.getElementById("btnNarrationCancel"),
    narrationAudio: document.getElementById("narrationAudio"),
    btnNarrationToLab: document.getElementById("btnNarrationToLab"),
    btnNarrationDownload: document.getElementById("btnNarrationDownload"),
    narrationStatus: document.getElementById("narrationStatus"),
    historyList: document.getElementById("historyList"),
    btnClearHistory: document.getElementById("btnClearHistory"),

    // Onglet 3 : Discussion
    rawScriptInput: document.getElementById("rawScriptInput"),
    btnLoadSampleScript: document.getElementById("btnLoadSampleScript"),
    btnExportDialogueJson: document.getElementById("btnExportDialogueJson"),
    inputImportDialogueJson: document.getElementById("inputImportDialogueJson"),
    btnParseScript: document.getElementById("btnParseScript"),
    chkDialogueNormalize: document.getElementById("chkDialogueNormalize"),
    btnAddDialogueRow: document.getElementById("btnAddDialogueRow"),
    btnClearDialogue: document.getElementById("btnClearDialogue"),
    dialogueTableBody: document.getElementById("dialogueTableBody"),
    btnDialogueGenerate: document.getElementById("btnDialogueGenerate"),
    btnDialogueCancel: document.getElementById("btnDialogueCancel"),
    dialogueProgress: document.getElementById("dialogueProgress"),
    dialogueProgressPct: document.getElementById("dialogueProgressPct"),
    dialogueAudio: document.getElementById("dialogueAudio"),
    btnDialogueToLab: document.getElementById("btnDialogueToLab"),
    btnDialogueDownload: document.getElementById("btnDialogueDownload"),
    dialogueStatus: document.getElementById("dialogueStatus"),

    // Onglet 4 : Doublage Vidéo
    inputVideoFile: document.getElementById("inputVideoFile"),
    dubVideoPlayer: document.getElementById("dubVideoPlayer"),
    videoPlaceholder: document.getElementById("videoPlaceholder"),
    btnCaptureTimecode: document.getElementById("btnCaptureTimecode"),
    lblVideoTime: document.getElementById("lblVideoTime"),
    btnPreviewDubSync: document.getElementById("btnPreviewDubSync"),
    btnStopDubSync: document.getElementById("btnStopDubSync"),
    rngOriginalVideoVol: document.getElementById("rngOriginalVideoVol"),
    lblOriginalVideoVol: document.getElementById("lblOriginalVideoVol"),
    rngDubVoiceVol: document.getElementById("rngDubVoiceVol"),
    lblDubVoiceVol: document.getElementById("lblDubVoiceVol"),
    btnAddDubCue: document.getElementById("btnAddDubCue"),
    btnClearDubCues: document.getElementById("btnClearDubCues"),
    dubCuesBody: document.getElementById("dubCuesBody"),
    btnGenerateDubTrack: document.getElementById("btnGenerateDubTrack"),
    btnCancelDub: document.getElementById("btnCancelDub"),
    dubProgress: document.getElementById("dubProgress"),
    dubProgressPct: document.getElementById("dubProgressPct"),
    btnExportDubAudio: document.getElementById("btnExportDubAudio"),
    btnExportDubVideo: document.getElementById("btnExportDubVideo"),
    dubStatus: document.getElementById("dubStatus"),

    // Onglet 5 : Lab Audio DSP
    inputLabAudioFile: document.getElementById("inputLabAudioFile"),
    btnLabLoadNarration: document.getElementById("btnLabLoadNarration"),
    btnLabLoadDialogue: document.getElementById("btnLabLoadDialogue"),
    labWaveformCanvas: document.getElementById("labWaveformCanvas"),
    labSourceInfo: document.getElementById("labSourceInfo"),
    labDurationInfo: document.getElementById("labDurationInfo"),
    dspPresets: document.querySelectorAll(".dsp-preset"),
    dspSpeed: document.getElementById("dspSpeed"),
    lblDspSpeed: document.getElementById("lblDspSpeed"),
    dspBass: document.getElementById("dspBass"),
    lblDspBass: document.getElementById("lblDspBass"),
    dspMid: document.getElementById("dspMid"),
    lblDspMid: document.getElementById("lblDspMid"),
    dspTreble: document.getElementById("dspTreble"),
    lblDspTreble: document.getElementById("lblDspTreble"),
    dspReverb: document.getElementById("dspReverb"),
    lblDspReverb: document.getElementById("lblDspReverb"),
    dspCompressor: document.getElementById("dspCompressor"),
    dspNormalize: document.getElementById("dspNormalize"),
    dspTrimSilence: document.getElementById("dspTrimSilence"),
    inputBgmFile: document.getElementById("inputBgmFile"),
    btnClearBgm: document.getElementById("btnClearBgm"),
    lblBgmName: document.getElementById("lblBgmName"),
    dspBgmVolume: document.getElementById("dspBgmVolume"),
    lblDspBgmVolume: document.getElementById("lblDspBgmVolume"),
    btnApplyDsp: document.getElementById("btnApplyDsp"),
    btnResetDsp: document.getElementById("btnResetDsp"),
    labAudioPlayer: document.getElementById("labAudioPlayer"),
    btnLabDownload: document.getElementById("btnLabDownload"),
    labStatus: document.getElementById("labStatus"),

    toastContainer: document.getElementById("toastContainer")
  };

  init();

  function init() {
    applyTheme(localStorage.getItem(STORAGE_THEME_KEY) || "light");

    el.apiKey.value = config.apiKey;
    el.modelSelect.value = config.model || DEFAULT_MODEL;
    el.endpointUrl.value = config.endpointUrl || DEFAULT_ENDPOINT;
    updateConfigIndicators();

    renderEmotionButtons();
    refreshVoiceUI();
    renderDialogueTable();
    renderDubCues();
    renderHistory();
    updateNarrationCharCount();
    drawEmptyWaveform();
    bindEvents();
  }

  function bindEvents() {
    // Thème & Tiroir paramètres
    el.btnToggleTheme.addEventListener("click", () => {
      const current = document.documentElement.getAttribute("data-theme") || "light";
      applyTheme(current === "light" ? "dark" : "light");
    });

    el.btnToggleSettings.addEventListener("click", () => toggleSettingsDrawer());
    el.btnOpenSettingsFromBanner.addEventListener("click", () => {
      toggleSettingsDrawer(true);
      el.apiKey.focus();
    });

    // Onglets
    el.tabBtns.forEach((btn) => {
      btn.addEventListener("click", () => switchTab(btn.dataset.tab));
    });

    // Config
    el.btnToggleKey.addEventListener("click", () => {
      const hidden = el.apiKey.type === "password";
      el.apiKey.type = hidden ? "text" : "password";
      el.btnToggleKey.textContent = hidden ? "Masquer" : "Afficher";
    });

    el.modelSelect.addEventListener("input", updateConfigIndicators);
    el.apiKey.addEventListener("input", updateConfigIndicators);

    el.btnSaveConfig.addEventListener("click", () => {
      config = {
        apiKey: el.apiKey.value.trim(),
        model: el.modelSelect.value.trim() || DEFAULT_MODEL,
        endpointUrl: el.endpointUrl.value.trim() || DEFAULT_ENDPOINT
      };
      localStorage.setItem(STORAGE_CONFIG_KEY, JSON.stringify(config));
      updateConfigIndicators();
      toggleSettingsDrawer(false);
      showToast("Paramètres API sauvegardés localement.", "ok");
    });

    // Import / Export voices.json
    el.btnExportJson.addEventListener("click", exportVoicesJson);
    el.inputImportVoices.addEventListener("change", importVoicesJson);

    // Onglet 1 : Voix
    el.voiceForm.addEventListener("submit", onSaveVoice);
    el.btnClearVoiceForm.addEventListener("click", clearVoiceForm);
    el.btnTestVoice.addEventListener("click", onTestVoice);

    // Onglet 2 : Narration
    el.narrationVoiceSelect.addEventListener("change", () => {
      const selected = voices.find((v) => v.id === el.narrationVoiceSelect.value);
      if (selected) el.narrationRefId.value = selected.referenceId;
    });

    el.narrationRefId.addEventListener("input", () => {
      const match = voices.find(
        (v) => v.referenceId.toLowerCase() === el.narrationRefId.value.trim().toLowerCase()
      );
      el.narrationVoiceSelect.value = match ? match.id : "";
    });

    el.narrationText.addEventListener("input", updateNarrationCharCount);
    el.btnNarrationGenerate.addEventListener("click", onGenerateNarration);
    el.btnNarrationCancel.addEventListener("click", () => activeAbortController?.abort());
    el.btnNarrationToLab.addEventListener("click", () => {
      if (narrationBlob) sendBlobToLab(narrationBlob, "Narration générée");
    });
    el.btnNarrationDownload.addEventListener("click", () => {
      if (narrationBlob) triggerDownload(narrationBlob, `narration_${timestamp()}.${narrationFormat}`);
    });
    el.btnClearHistory.addEventListener("click", () => {
      sessionHistory.forEach((h) => URL.revokeObjectURL(h.url));
      sessionHistory = [];
      renderHistory();
    });

    // Onglet 3 : Studio Discussion
    el.btnLoadSampleScript.addEventListener("click", onLoadSampleScript);
    el.btnExportDialogueJson.addEventListener("click", exportDialogueScriptJson);
    el.inputImportDialogueJson.addEventListener("change", importDialogueScriptJson);
    el.btnParseScript.addEventListener("click", onParseRawScript);
    el.btnAddDialogueRow.addEventListener("click", () => {
      dialogueRows.push({ voiceId: voices[0]?.id || "", text: "", silenceAfterMs: 400 });
      renderDialogueTable();
    });
    el.btnClearDialogue.addEventListener("click", () => {
      dialogueRows = [];
      renderDialogueTable();
    });
    el.btnDialogueGenerate.addEventListener("click", onGenerateDialogue);
    el.btnDialogueCancel.addEventListener("click", () => activeAbortController?.abort());
    el.btnDialogueToLab.addEventListener("click", () => {
      if (dialogueBlob) sendBlobToLab(dialogueBlob, "Discussion multi-voix");
    });
    el.btnDialogueDownload.addEventListener("click", () => {
      if (dialogueBlob) triggerDownload(dialogueBlob, `discussion_${timestamp()}.wav`);
    });

    // Onglet 4 : Doublage Vidéo
    el.inputVideoFile.addEventListener("change", onVideoFileSelected);
    el.dubVideoPlayer.addEventListener("timeupdate", () => {
      el.lblVideoTime.textContent = `${el.dubVideoPlayer.currentTime.toFixed(2)} s`;
    });
    el.btnCaptureTimecode.addEventListener("click", () => {
      dubCues.push({
        startSec: Number(el.dubVideoPlayer.currentTime.toFixed(2)),
        voiceId: voices[0]?.id || "",
        text: ""
      });
      dubCues.sort((a, b) => a.startSec - b.startSec);
      renderDubCues();
      showToast(`Timecode ${el.dubVideoPlayer.currentTime.toFixed(2)} s ajouté.`, "ok");
    });
    el.btnAddDubCue.addEventListener("click", () => {
      dubCues.push({ startSec: 0, voiceId: voices[0]?.id || "", text: "" });
      renderDubCues();
    });
    el.btnClearDubCues.addEventListener("click", () => {
      dubCues = [];
      renderDubCues();
    });
    el.rngOriginalVideoVol.addEventListener("input", () => {
      el.lblOriginalVideoVol.textContent = `${el.rngOriginalVideoVol.value}%`;
    });
    el.rngDubVoiceVol.addEventListener("input", () => {
      el.lblDubVoiceVol.textContent = `${el.rngDubVoiceVol.value}%`;
    });
    el.btnGenerateDubTrack.addEventListener("click", onGenerateDubTrack);
    el.btnCancelDub.addEventListener("click", () => activeAbortController?.abort());
    el.btnPreviewDubSync.addEventListener("click", previewDubSync);
    el.btnStopDubSync.addEventListener("click", stopDubPreview);
    el.btnExportDubAudio.addEventListener("click", () => {
      if (dubAudioBlob) triggerDownload(dubAudioBlob, `doublage_audio_${timestamp()}.wav`);
    });
    el.btnExportDubVideo.addEventListener("click", exportDubbedVideoWebm);

    // Onglet 5 : Lab Audio DSP
    el.inputLabAudioFile.addEventListener("change", onLabAudioFileSelected);
    el.btnLabLoadNarration.addEventListener("click", () => {
      if (narrationBlob) sendBlobToLab(narrationBlob, "Narration générée", false);
      else showToast("Aucune narration générée pour l'instant.", "error");
    });
    el.btnLabLoadDialogue.addEventListener("click", () => {
      if (dialogueBlob) sendBlobToLab(dialogueBlob, "Discussion multi-voix", false);
      else showToast("Aucune discussion générée pour l'instant.", "error");
    });

    el.dspPresets.forEach((btn) => {
      btn.addEventListener("click", () => applyDspPreset(btn.dataset.preset));
    });

    el.dspSpeed.addEventListener("input", () => {
      el.lblDspSpeed.textContent = `${Number(el.dspSpeed.value).toFixed(2)}x`;
    });
    el.dspBass.addEventListener("input", () => {
      el.lblDspBass.textContent = `${el.dspBass.value} dB`;
    });
    el.dspMid.addEventListener("input", () => {
      el.lblDspMid.textContent = `${el.dspMid.value} dB`;
    });
    el.dspTreble.addEventListener("input", () => {
      el.lblDspTreble.textContent = `${el.dspTreble.value} dB`;
    });
    el.dspReverb.addEventListener("input", () => {
      el.lblDspReverb.textContent = `${el.dspReverb.value}%`;
    });
    el.dspBgmVolume.addEventListener("input", () => {
      el.lblDspBgmVolume.textContent = `${el.dspBgmVolume.value}%`;
    });

    el.inputBgmFile.addEventListener("change", onBgmFileSelected);
    el.btnClearBgm.addEventListener("click", () => {
      labBgmBuffer = null;
      el.lblBgmName.textContent = "Aucune musique sélectionnée.";
      el.btnClearBgm.classList.add("hidden");
    });
    el.btnApplyDsp.addEventListener("click", onApplyDsp);
    el.btnResetDsp.addEventListener("click", () => applyDspPreset("flat"));
    el.btnLabDownload.addEventListener("click", () => {
      if (labMasterBlob) triggerDownload(labMasterBlob, `master_${timestamp()}.wav`);
    });
  }

  function switchTab(target) {
    el.tabBtns.forEach((b) => {
      const active = b.dataset.tab === target;
      b.classList.toggle("active", active);
      b.setAttribute("aria-selected", String(active));
    });
    el.tabPanels.forEach((panel) => {
      panel.classList.toggle("active", panel.id === `tab-${target}`);
    });
  }

  // --- Thème & Config ---

  function applyTheme(theme) {
    const normalized = theme === "dark" ? "dark" : "light";
    document.documentElement.setAttribute("data-theme", normalized);
    localStorage.setItem(STORAGE_THEME_KEY, normalized);
    el.themeIcon.textContent = normalized === "dark" ? "☀️" : "🌙";
    if (labSourceBuffer) drawWaveform(labSourceBuffer);
  }

  function toggleSettingsDrawer(forceOpen) {
    const isHidden = el.settingsDrawer.classList.contains("hidden");
    const open = typeof forceOpen === "boolean" ? forceOpen : isHidden;
    el.settingsDrawer.classList.toggle("hidden", !open);
    el.btnToggleSettings.setAttribute("aria-expanded", String(open));
  }

  function updateConfigIndicators() {
    const model = el.modelSelect.value.trim() || DEFAULT_MODEL;
    const isFree = model.toLowerCase() === DEFAULT_MODEL;
    el.modelBadge.textContent = isFree ? `${model} · Gratuit 0$` : model;
    el.modelBadge.className = `badge ${isFree ? "badge-free" : "badge-paid"}`;

    const hasKey = Boolean(el.apiKey.value.trim());
    el.apiKeyStatusPill.textContent = hasKey ? "Clé API configurée" : "Clé API requise";
    el.apiKeyStatusPill.className = `status-pill ${hasKey ? "status-pill-ok" : "status-pill-warn"}`;
    el.welcomeBanner.classList.toggle("hidden", hasKey);
  }

  function loadConfig() {
    try {
      const raw = localStorage.getItem(STORAGE_CONFIG_KEY);
      if (!raw) return { apiKey: "", model: DEFAULT_MODEL, endpointUrl: DEFAULT_ENDPOINT };
      const parsed = JSON.parse(raw);
      let endpointUrl = parsed.endpointUrl || DEFAULT_ENDPOINT;
      if (IS_LOCAL_SERVER && endpointUrl === FISH_API_URL) {
        endpointUrl = "/api/tts";
      }
      return {
        apiKey: parsed.apiKey || "",
        model: parsed.model || DEFAULT_MODEL,
        endpointUrl
      };
    } catch {
      return { apiKey: "", model: DEFAULT_MODEL, endpointUrl: DEFAULT_ENDPOINT };
    }
  }

  function loadVoices() {
    try {
      const raw = localStorage.getItem(STORAGE_VOICES_KEY);
      if (!raw) return [];
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? parsed.map(normalizeVoice).filter((v) => v.name && v.referenceId) : [];
    } catch {
      return [];
    }
  }

  function saveVoices() {
    localStorage.setItem(STORAGE_VOICES_KEY, JSON.stringify(voices));
  }

  function normalizeVoice(item) {
    return {
      id: item.id || item.Id || generateId(),
      name: String(item.name ?? item.Name ?? "").trim(),
      languageStyle: String(item.languageStyle ?? item.LanguageStyle ?? "").trim(),
      referenceId: String(item.referenceId ?? item.ReferenceId ?? "").trim()
    };
  }

  function exportVoicesJson() {
    const payload = voices.map((v) => ({
      Id: v.id,
      Name: v.name,
      LanguageStyle: v.languageStyle,
      ReferenceId: v.referenceId
    }));
    const blob = new Blob([JSON.stringify(payload, null, 2)], { type: "application/json" });
    triggerDownload(blob, "voices.json");
    showToast("Fichier voices.json exporté.", "ok");
  }

  async function importVoicesJson(event) {
    const file = event.target.files?.[0];
    if (!file) return;
    try {
      const text = await file.text();
      const parsed = JSON.parse(text);
      if (!Array.isArray(parsed)) throw new Error("Le fichier JSON doit contenir un tableau de voix.");
      voices = parsed.map(normalizeVoice).filter((v) => v.name && v.referenceId);
      saveVoices();
      refreshVoiceUI();
      renderDialogueTable();
      renderDubCues();
      const msg = `${voices.length} voix importée(s) depuis ${file.name}.`;
      setStatus(el.voiceStatus, msg, "ok");
      showToast(msg, "ok");
    } catch (err) {
      setStatus(el.voiceStatus, `Import impossible : ${err.message}`, "error");
      showToast(`Import impossible : ${err.message}`, "error");
    } finally {
      event.target.value = "";
    }
  }

  // --- Onglet 1 : Voix ---

  function refreshVoiceUI() {
    el.voicesCount.textContent = `${voices.length} voix`;
    el.voicesTableBody.innerHTML = "";

    if (voices.length === 0) {
      const tr = document.createElement("tr");
      tr.innerHTML = `
        <td colspan="4" class="empty-state">
          <span class="empty-state-icon">🎙️</span>
          Aucune voix pour le moment. Ajoutez votre première voix à droite ou importez un fichier <code>voices.json</code>.
        </td>`;
      el.voicesTableBody.appendChild(tr);
    } else {
      voices.forEach((voice) => {
        const tr = document.createElement("tr");

        const tdName = document.createElement("td");
        const cell = document.createElement("div");
        cell.className = "voice-cell";
        const avatar = document.createElement("span");
        avatar.className = "voice-avatar";
        avatar.textContent = getInitials(voice.name);
        const nameText = document.createElement("strong");
        nameText.textContent = voice.name;
        cell.append(avatar, nameText);
        tdName.appendChild(cell);

        const tdStyle = document.createElement("td");
        tdStyle.textContent = voice.languageStyle || "—";

        const tdRef = document.createElement("td");
        tdRef.className = "mono";
        tdRef.textContent = voice.referenceId;

        const tdActions = document.createElement("td");
        const wrap = document.createElement("div");
        wrap.className = "btn-row";

        const btnEdit = document.createElement("button");
        btnEdit.type = "button";
        btnEdit.className = "btn btn-soft btn-sm";
        btnEdit.textContent = "Éditer";
        btnEdit.addEventListener("click", () => editVoice(voice));

        const btnDel = document.createElement("button");
        btnDel.type = "button";
        btnDel.className = "btn btn-danger btn-sm";
        btnDel.textContent = "Suppr.";
        btnDel.addEventListener("click", () => deleteVoice(voice.id));

        wrap.append(btnEdit, btnDel);
        tdActions.appendChild(wrap);
        tr.append(tdName, tdStyle, tdRef, tdActions);
        el.voicesTableBody.appendChild(tr);
      });
    }

    const currentRef = el.narrationRefId.value.trim();
    el.narrationVoiceSelect.innerHTML = "";

    const defaultOpt = document.createElement("option");
    defaultOpt.value = "";
    defaultOpt.textContent = "(ID personnalisé / Voix par défaut)";
    el.narrationVoiceSelect.appendChild(defaultOpt);

    voices.forEach((v) => {
      const opt = document.createElement("option");
      opt.value = v.id;
      opt.textContent = v.languageStyle ? `${v.name} (${v.languageStyle})` : v.name;
      el.narrationVoiceSelect.appendChild(opt);
    });

    const match = voices.find((v) => v.referenceId.toLowerCase() === currentRef.toLowerCase());
    el.narrationVoiceSelect.value = match ? match.id : "";
  }

  function onSaveVoice(e) {
    e.preventDefault();
    const name = el.voiceName.value.trim();
    const style = el.voiceStyle.value.trim();
    const refId = el.voiceRefId.value.trim();

    if (!name || !refId) {
      setStatus(el.voiceStatus, "Nom et reference_id obligatoires.", "error");
      return;
    }

    const editingId = el.editingVoiceId.value;
    if (editingId) {
      const target = voices.find((v) => v.id === editingId);
      if (target) {
        target.name = name;
        target.languageStyle = style;
        target.referenceId = refId;
      }
    } else {
      voices.push({ id: generateId(), name, languageStyle: style, referenceId: refId });
    }

    saveVoices();
    refreshVoiceUI();
    renderDialogueTable();
    renderDubCues();
    clearVoiceForm();
    setStatus(el.voiceStatus, `Voix « ${name} » enregistrée.`, "ok");
    showToast(`Voix « ${name} » enregistrée.`, "ok");
  }

  function editVoice(voice) {
    el.editingVoiceId.value = voice.id;
    el.voiceName.value = voice.name;
    el.voiceStyle.value = voice.languageStyle;
    el.voiceRefId.value = voice.referenceId;
    el.voiceFormTitle.textContent = `Modifier : ${voice.name}`;
  }

  function deleteVoice(id) {
    const voice = voices.find((v) => v.id === id);
    if (!voice || !confirm(`Supprimer la voix « ${voice.name} » ?`)) return;

    voices = voices.filter((v) => v.id !== id);
    dialogueRows.forEach((r) => { if (r.voiceId === id) r.voiceId = ""; });
    dubCues.forEach((c) => { if (c.voiceId === id) c.voiceId = ""; });

    saveVoices();
    refreshVoiceUI();
    renderDialogueTable();
    renderDubCues();
    if (el.editingVoiceId.value === id) clearVoiceForm();
    setStatus(el.voiceStatus, `Voix « ${voice.name} » supprimée.`, "ok");
    showToast(`Voix « ${voice.name} » supprimée.`, "ok");
  }

  function clearVoiceForm() {
    el.editingVoiceId.value = "";
    el.voiceName.value = "";
    el.voiceStyle.value = "";
    el.voiceRefId.value = "";
    el.voiceFormTitle.textContent = "Nouvelle voix";
  }

  async function onTestVoice() {
    const refId = el.voiceRefId.value.trim();
    if (!refId) {
      setStatus(el.voiceStatus, "Saisissez ou éditez une voix avec son reference_id pour la tester.", "error");
      return;
    }
    const phrase = el.voiceTestPhrase.value.trim() || "Bonjour, ceci est un test vocal.";

    el.btnTestVoice.disabled = true;
    setStatus(el.voiceStatus, "Génération de l'aperçu audio...");

    try {
      const buffer = await synthesizeSpeech({ text: phrase, referenceId: refId, format: "wav" });
      const blob = new Blob([buffer], { type: "audio/wav" });
      if (voiceTestUrl) URL.revokeObjectURL(voiceTestUrl);
      voiceTestUrl = URL.createObjectURL(blob);

      el.voiceTestAudio.src = voiceTestUrl;
      el.voiceTestAudio.classList.remove("hidden");
      await el.voiceTestAudio.play().catch(() => {});
      setStatus(el.voiceStatus, "Aperçu prêt.", "ok");
    } catch (err) {
      setStatus(el.voiceStatus, err.message, "error");
      showToast(err.message, "error");
    } finally {
      el.btnTestVoice.disabled = false;
    }
  }

  // --- Onglet 2 : Narration + Découpage long texte + Historique ---

  function renderEmotionButtons() {
    el.narrationEmotionBtns.innerHTML = "";
    EMOTION_TAGS.forEach((tag) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "emotion-chip";
      btn.textContent = tag;
      btn.addEventListener("click", () => {
        insertAtCursor(el.narrationText, `${tag} `);
        updateNarrationCharCount();
      });
      el.narrationEmotionBtns.appendChild(btn);
    });
  }

  function updateNarrationCharCount() {
    const len = el.narrationText.value.length;
    el.narrationCharCount.textContent = `${len} caractère${len > 1 ? "s" : ""}`;
  }

  function splitTextIntoChunks(text, maxLen = 400) {
    const clean = text.trim();
    if (clean.length <= maxLen) return [clean];

    const sentences = clean.split(/(?<=[.!?\n])\s+/).filter(Boolean);
    const chunks = [];
    let current = "";

    for (const s of sentences) {
      if ((current + " " + s).trim().length <= maxLen) {
        current = (current + " " + s).trim();
      } else {
        if (current) chunks.push(current);
        if (s.length <= maxLen) {
          current = s;
        } else {
          // Découpe secours sur mots si une phrase dépasse maxLen
          const words = s.split(/\s+/);
          current = "";
          for (const w of words) {
            if ((current + " " + w).trim().length <= maxLen) {
              current = (current + " " + w).trim();
            } else {
              if (current) chunks.push(current);
              current = w;
            }
          }
        }
      }
    }
    if (current) chunks.push(current);
    return chunks.length ? chunks : [clean];
  }

  async function onGenerateNarration() {
    const text = el.narrationText.value.trim();
    if (!text) {
      setStatus(el.narrationStatus, "Veuillez saisir un texte à synthétiser.", "error");
      return;
    }

    const format = el.narrationFormat.value === "mp3" ? "mp3" : "wav";
    const refId = el.narrationRefId.value.trim() || null;
    const chunks = el.chkNarrationSplitLong.checked ? splitTextIntoChunks(text, 400) : [text];

    activeAbortController = new AbortController();
    el.btnNarrationGenerate.disabled = true;
    el.btnNarrationCancel.disabled = false;

    try {
      let finalBlob;
      let finalFormat = format;

      if (chunks.length === 1) {
        setStatus(el.narrationStatus, `Appel à Fish Audio (${getActiveModel()}, ${format.toUpperCase()})...`);
        const buffer = await synthesizeSpeech({
          text: chunks[0],
          referenceId: refId,
          format,
          signal: activeAbortController.signal
        });
        finalBlob = new Blob([buffer], { type: format === "mp3" ? "audio/mpeg" : "audio/wav" });
      } else {
        const segments = [];
        for (let i = 0; i < chunks.length; i++) {
          setStatus(el.narrationStatus, `Texte long — segment ${i + 1}/${chunks.length}...`);
          const buffer = await synthesizeSpeech({
            text: chunks[i],
            referenceId: refId,
            format: "wav",
            signal: activeAbortController.signal
          });
          segments.push({ arrayBuffer: buffer, silenceAfterMs: i < chunks.length - 1 ? 250 : 0 });
        }
        setStatus(el.narrationStatus, "Assemblage des segments en WAV...");
        finalBlob = await mergeAudioSegmentsToWav(segments, false);
        finalFormat = "wav";
      }

      narrationFormat = finalFormat;
      narrationBlob = finalBlob;
      if (narrationUrl) URL.revokeObjectURL(narrationUrl);
      narrationUrl = URL.createObjectURL(narrationBlob);

      el.narrationAudio.src = narrationUrl;
      el.btnNarrationDownload.disabled = false;
      el.btnNarrationToLab.disabled = false;
      await el.narrationAudio.play().catch(() => {});

      addHistoryItem({
        label: text.slice(0, 68) + (text.length > 68 ? "..." : ""),
        blob: narrationBlob,
        format: narrationFormat
      });

      setStatus(el.narrationStatus, `Audio généré (${formatBytes(narrationBlob.size)}).`, "ok");
      showToast("Narration générée avec succès.", "ok");
    } catch (err) {
      if (err.name === "AbortError") {
        setStatus(el.narrationStatus, "Génération annulée.");
      } else {
        setStatus(el.narrationStatus, err.message, "error");
        showToast(err.message, "error");
      }
    } finally {
      activeAbortController = null;
      el.btnNarrationGenerate.disabled = false;
      el.btnNarrationCancel.disabled = true;
    }
  }

  function addHistoryItem({ label, blob, format }) {
    const url = URL.createObjectURL(blob);
    sessionHistory.unshift({
      id: generateId(),
      time: new Date().toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit", second: "2-digit" }),
      label,
      blob,
      format,
      url
    });
    if (sessionHistory.length > 15) {
      const removed = sessionHistory.pop();
      URL.revokeObjectURL(removed.url);
    }
    renderHistory();
  }

  function renderHistory() {
    el.historyList.innerHTML = "";
    if (sessionHistory.length === 0) {
      el.historyList.innerHTML = `<p class="muted">Aucune génération effectuée durant cette session.</p>`;
      return;
    }

    sessionHistory.forEach((item) => {
      const row = document.createElement("div");
      row.className = "history-item";

      const meta = document.createElement("div");
      meta.className = "history-meta";
      const title = document.createElement("strong");
      title.textContent = item.label;
      const sub = document.createElement("small");
      sub.textContent = `${item.time} · ${item.format.toUpperCase()} · ${formatBytes(item.blob.size)}`;
      meta.append(title, sub);

      const actions = document.createElement("div");
      actions.className = "btn-row";

      const audio = document.createElement("audio");
      audio.controls = true;
      audio.src = item.url;
      audio.className = "audio-player";

      const btnLab = document.createElement("button");
      btnLab.type = "button";
      btnLab.className = "btn btn-secondary btn-sm";
      btnLab.textContent = "🎛️ Lab";
      btnLab.addEventListener("click", () => sendBlobToLab(item.blob, item.label));

      const btnDl = document.createElement("button");
      btnDl.type = "button";
      btnDl.className = "btn btn-success btn-sm";
      btnDl.textContent = "⬇";
      btnDl.addEventListener("click", () => triggerDownload(item.blob, `prise_${item.id.slice(0, 6)}.${item.format}`));

      actions.append(audio, btnLab, btnDl);
      row.append(meta, actions);
      el.historyList.appendChild(row);
    });
  }

  // --- Onglet 3 : Studio Discussion ---

  function onLoadSampleScript() {
    const speakerA = voices[0]?.name || "Alice";
    const speakerB = voices[1]?.name || voices[0]?.name || "Bob";
    el.rawScriptInput.value =
      `${speakerA}: [excited] Salut ${speakerB} ! Tu as entendu les nouvelles voix de Fish Audio ?\n` +
      `${speakerB}: [chuckle] Oui ! Avec le modèle gratuit s2.1-pro-free, le rendu est super naturel.`;
    showToast("Exemple chargé. Cliquez sur « Convertir en lignes → ».", "ok");
  }

  function exportDialogueScriptJson() {
    const blob = new Blob([JSON.stringify(dialogueRows, null, 2)], { type: "application/json" });
    triggerDownload(blob, `dialogue_script_${timestamp()}.json`);
    showToast("Script de dialogue exporté.", "ok");
  }

  async function importDialogueScriptJson(event) {
    const file = event.target.files?.[0];
    if (!file) return;
    try {
      const parsed = JSON.parse(await file.text());
      if (!Array.isArray(parsed)) throw new Error("Format JSON invalide.");
      dialogueRows = parsed.map((r) => ({
        voiceId: String(r.voiceId || r.VoiceId || ""),
        text: String(r.text || r.Text || ""),
        silenceAfterMs: Math.max(0, Number(r.silenceAfterMs ?? r.SilenceAfterMs ?? 400))
      }));
      renderDialogueTable();
      showToast(`${dialogueRows.length} réplique(s) chargée(s).`, "ok");
    } catch (err) {
      showToast(`Erreur script : ${err.message}`, "error");
    } finally {
      event.target.value = "";
    }
  }

  function onParseRawScript() {
    const raw = el.rawScriptInput.value.trim();
    if (!raw) {
      setStatus(el.dialogueStatus, "Collez un script au format 'NomVoix: Texte' avant de convertir.", "error");
      return;
    }

    const lines = raw.split(/\r?\n/).map((l) => l.trim()).filter(Boolean);
    const parsed = [];
    const unknown = new Set();

    for (const line of lines) {
      const idx = line.indexOf(":");
      if (idx <= 0) continue;

      const speaker = line.slice(0, idx).trim();
      const text = line.slice(idx + 1).trim();
      if (!text) continue;

      const voice = voices.find((v) => v.name.toLowerCase() === speaker.toLowerCase());
      if (!voice) unknown.add(speaker);

      parsed.push({
        voiceId: voice ? voice.id : "",
        text,
        silenceAfterMs: 400
      });
    }

    if (parsed.length === 0) {
      setStatus(el.dialogueStatus, "Aucune réplique valide détectée (utilisez 'NomVoix: Texte').", "error");
      return;
    }

    dialogueRows = parsed;
    renderDialogueTable();

    if (unknown.size > 0) {
      setStatus(
        el.dialogueStatus,
        `${parsed.length} réplique(s) importée(s). Voix non reconnue(s) : ${[...unknown].join(", ")}.`,
        "error"
      );
    } else {
      setStatus(el.dialogueStatus, `${parsed.length} réplique(s) importée(s) avec succès.`, "ok");
      showToast(`${parsed.length} réplique(s) convertie(s).`, "ok");
    }
  }

  function renderDialogueTable() {
    el.dialogueTableBody.innerHTML = "";

    if (dialogueRows.length === 0) {
      const tr = document.createElement("tr");
      tr.innerHTML = `
        <td colspan="5" class="empty-state">
          <span class="empty-state-icon">💬</span>
          Aucune réplique pour le moment. Cliquez sur <strong>+ Ajouter une réplique</strong> ou importez un script ci-dessus.
        </td>`;
      el.dialogueTableBody.appendChild(tr);
      return;
    }

    dialogueRows.forEach((row, index) => {
      const tr = document.createElement("tr");

      const tdIdx = document.createElement("td");
      tdIdx.innerHTML = `<span class="count-pill">${index + 1}</span>`;

      const tdSpeaker = document.createElement("td");
      const select = buildVoiceSelect(row.voiceId, (val) => { row.voiceId = val; });
      tdSpeaker.appendChild(select);

      const tdText = document.createElement("td");
      const inputText = document.createElement("input");
      inputText.type = "text";
      inputText.value = row.text;
      inputText.placeholder = "Ex: [excited] Bonjour !";
      inputText.addEventListener("input", () => { row.text = inputText.value; });
      tdText.appendChild(inputText);

      const tdSilence = document.createElement("td");
      const inputSilence = document.createElement("input");
      inputSilence.type = "number";
      inputSilence.min = "0";
      inputSilence.step = "50";
      inputSilence.value = String(row.silenceAfterMs);
      inputSilence.addEventListener("input", () => {
        row.silenceAfterMs = Math.max(0, Number.parseInt(inputSilence.value, 10) || 0);
      });
      tdSilence.appendChild(inputSilence);

      const tdActions = document.createElement("td");
      const btnWrap = document.createElement("div");
      btnWrap.className = "btn-row";

      const btnUp = document.createElement("button");
      btnUp.type = "button";
      btnUp.className = "btn btn-soft btn-sm";
      btnUp.textContent = "↑";
      btnUp.disabled = index === 0;
      btnUp.addEventListener("click", () => moveDialogueRow(index, -1));

      const btnDown = document.createElement("button");
      btnDown.type = "button";
      btnDown.className = "btn btn-soft btn-sm";
      btnDown.textContent = "↓";
      btnDown.disabled = index === dialogueRows.length - 1;
      btnDown.addEventListener("click", () => moveDialogueRow(index, 1));

      const btnDel = document.createElement("button");
      btnDel.type = "button";
      btnDel.className = "btn btn-danger btn-sm";
      btnDel.textContent = "×";
      btnDel.addEventListener("click", () => {
        dialogueRows.splice(index, 1);
        renderDialogueTable();
      });

      btnWrap.append(btnUp, btnDown, btnDel);
      tdActions.appendChild(btnWrap);

      tr.append(tdIdx, tdSpeaker, tdText, tdSilence, tdActions);
      el.dialogueTableBody.appendChild(tr);
    });
  }

  function moveDialogueRow(index, delta) {
    const target = index + delta;
    if (target < 0 || target >= dialogueRows.length) return;
    const [item] = dialogueRows.splice(index, 1);
    dialogueRows.splice(target, 0, item);
    renderDialogueTable();
  }

  async function onGenerateDialogue() {
    if (dialogueRows.length === 0) {
      setStatus(el.dialogueStatus, "Ajoutez au moins une réplique.", "error");
      return;
    }

    const validatedLines = [];
    for (let i = 0; i < dialogueRows.length; i++) {
      const row = dialogueRows[i];
      if (!row.text.trim()) {
        setStatus(el.dialogueStatus, `La réplique #${i + 1} est vide.`, "error");
        return;
      }
      const voice = voices.find((v) => v.id === row.voiceId);
      if (!voice || !voice.referenceId) {
        setStatus(el.dialogueStatus, `Sélectionnez une voix valide pour la réplique #${i + 1}.`, "error");
        return;
      }
      validatedLines.push({
        speakerName: voice.name,
        referenceId: voice.referenceId,
        text: row.text.trim(),
        silenceAfterMs: Math.max(0, Number(row.silenceAfterMs) || 0)
      });
    }

    activeAbortController = new AbortController();
    el.btnDialogueGenerate.disabled = true;
    el.btnDialogueCancel.disabled = false;
    updateProgress(el.dialogueProgress, el.dialogueProgressPct, 0);

    try {
      const segments = [];
      for (let i = 0; i < validatedLines.length; i++) {
        const line = validatedLines[i];
        setStatus(
          el.dialogueStatus,
          `Synthèse séquentielle ${i + 1}/${validatedLines.length} (${line.speakerName})...`
        );

        const audioBuffer = await synthesizeSpeech({
          text: line.text,
          referenceId: line.referenceId,
          format: "wav",
          signal: activeAbortController.signal
        });

        segments.push({
          arrayBuffer: audioBuffer,
          silenceAfterMs: i < validatedLines.length - 1 ? line.silenceAfterMs : 0
        });

        updateProgress(el.dialogueProgress, el.dialogueProgressPct, Math.round(((i + 1) / validatedLines.length) * 85));
      }

      setStatus(el.dialogueStatus, "Fusion Web Audio + silences en WAV...");
      dialogueBlob = await mergeAudioSegmentsToWav(segments, el.chkDialogueNormalize.checked);
      updateProgress(el.dialogueProgress, el.dialogueProgressPct, 100);

      if (dialogueUrl) URL.revokeObjectURL(dialogueUrl);
      dialogueUrl = URL.createObjectURL(dialogueBlob);
      el.dialogueAudio.src = dialogueUrl;
      el.btnDialogueDownload.disabled = false;
      el.btnDialogueToLab.disabled = false;
      await el.dialogueAudio.play().catch(() => {});

      addHistoryItem({
        label: `Discussion (${validatedLines.length} répliques)`,
        blob: dialogueBlob,
        format: "wav"
      });

      const msg = `Discussion générée (${validatedLines.length} répliques, ${formatBytes(dialogueBlob.size)}).`;
      setStatus(el.dialogueStatus, msg, "ok");
      showToast(msg, "ok");
    } catch (err) {
      updateProgress(el.dialogueProgress, el.dialogueProgressPct, 0);
      if (err.name === "AbortError") {
        setStatus(el.dialogueStatus, "Génération annulée.");
      } else {
        setStatus(el.dialogueStatus, err.message, "error");
        showToast(err.message, "error");
      }
    } finally {
      activeAbortController = null;
      el.btnDialogueGenerate.disabled = false;
      el.btnDialogueCancel.disabled = true;
    }
  }

  // --- Onglet 4 : Studio Vidéo & Doublage ---

  function onVideoFileSelected(event) {
    const file = event.target.files?.[0];
    if (!file) return;

    stopDubPreview();
    videoFile = file;
    if (videoObjectUrl) URL.revokeObjectURL(videoObjectUrl);
    videoObjectUrl = URL.createObjectURL(file);

    el.dubVideoPlayer.src = videoObjectUrl;
    el.dubVideoPlayer.classList.add("loaded");
    el.videoPlaceholder.classList.add("hidden");
    el.btnCaptureTimecode.disabled = false;
    el.btnGenerateDubTrack.disabled = false;
    setStatus(el.dubStatus, `Vidéo chargée : ${file.name}. Placez des répliques avec « Capturer timecode ».`, "ok");
  }

  function renderDubCues() {
    el.dubCuesBody.innerHTML = "";

    if (dubCues.length === 0) {
      const tr = document.createElement("tr");
      tr.innerHTML = `
        <td colspan="4" class="empty-state">
          <span class="empty-state-icon">⏱️</span>
          Aucune réplique horodatée. Lisez la vidéo et cliquez sur <strong>Capturer timecode</strong> ou <strong>+ Réplique</strong>.
        </td>`;
      el.dubCuesBody.appendChild(tr);
      return;
    }

    dubCues.forEach((cue, idx) => {
      const tr = document.createElement("tr");

      const tdStart = document.createElement("td");
      const inpStart = document.createElement("input");
      inpStart.type = "number";
      inpStart.min = "0";
      inpStart.step = "0.1";
      inpStart.value = String(cue.startSec);
      inpStart.addEventListener("input", () => {
        cue.startSec = Math.max(0, Number.parseFloat(inpStart.value) || 0);
      });
      tdStart.appendChild(inpStart);

      const tdVoice = document.createElement("td");
      tdVoice.appendChild(buildVoiceSelect(cue.voiceId, (val) => { cue.voiceId = val; }));

      const tdText = document.createElement("td");
      const inpText = document.createElement("input");
      inpText.type = "text";
      inpText.value = cue.text;
      inpText.placeholder = "Texte doublé...";
      inpText.addEventListener("input", () => { cue.text = inpText.value; });
      tdText.appendChild(inpText);

      const tdDel = document.createElement("td");
      const btnDel = document.createElement("button");
      btnDel.type = "button";
      btnDel.className = "btn btn-danger btn-sm";
      btnDel.textContent = "×";
      btnDel.addEventListener("click", () => {
        dubCues.splice(idx, 1);
        renderDubCues();
      });
      tdDel.appendChild(btnDel);

      tr.append(tdStart, tdVoice, tdText, tdDel);
      el.dubCuesBody.appendChild(tr);
    });
  }

  async function onGenerateDubTrack() {
    if (!videoFile) {
      setStatus(el.dubStatus, "Chargez d'abord une vidéo.", "error");
      return;
    }
    if (dubCues.length === 0) {
      setStatus(el.dubStatus, "Ajoutez au moins une réplique sur la timeline.", "error");
      return;
    }

    const sortedCues = [...dubCues].sort((a, b) => a.startSec - b.startSec);
    for (let i = 0; i < sortedCues.length; i++) {
      const c = sortedCues[i];
      if (!c.text.trim()) {
        setStatus(el.dubStatus, `La réplique à ${c.startSec} s est vide.`, "error");
        return;
      }
      const voice = voices.find((v) => v.id === c.voiceId);
      if (!voice || !voice.referenceId) {
        setStatus(el.dubStatus, `Sélectionnez une voix pour la réplique à ${c.startSec} s.`, "error");
        return;
      }
      c.voiceName = voice.name;
      c.referenceId = voice.referenceId;
    }

    activeAbortController = new AbortController();
    el.btnGenerateDubTrack.disabled = true;
    el.btnCancelDub.disabled = false;
    updateProgress(el.dubProgress, el.dubProgressPct, 0);

    try {
      const AudioCtx = window.AudioContext || window.webkitAudioContext;
      const decodeCtx = new AudioCtx();
      const sampleRate = 44100;

      const renderedCues = [];
      let maxEndSec = el.dubVideoPlayer.duration || 0;

      try {
        for (let i = 0; i < sortedCues.length; i++) {
          const cue = sortedCues[i];
          setStatus(el.dubStatus, `Synthèse doublage ${i + 1}/${sortedCues.length} (${cue.voiceName} à ${cue.startSec} s)...`);
          const raw = await synthesizeSpeech({
            text: cue.text.trim(),
            referenceId: cue.referenceId,
            format: "wav",
            signal: activeAbortController.signal
          });
          const decoded = await decodeCtx.decodeAudioData(raw.slice(0));
          const mono = await resampleToMono(decoded, sampleRate);
          renderedCues.push({ startSec: cue.startSec, samples: mono });
          maxEndSec = Math.max(maxEndSec, cue.startSec + mono.length / sampleRate);
          updateProgress(el.dubProgress, el.dubProgressPct, Math.round(((i + 1) / sortedCues.length) * 75));
        }

        const totalSamples = Math.max(1, Math.ceil(maxEndSec * sampleRate));
        const mixSamples = new Float32Array(totalSamples);

        // Option : conserver une part de l'audio original de la vidéo (ex: ambiance)
        const origVol = Number(el.rngOriginalVideoVol.value) / 100;
        if (origVol > 0 && videoFile) {
          setStatus(el.dubStatus, "Extraction & mixage de l'audio original de la vidéo...");
          try {
            const videoBytes = await videoFile.arrayBuffer();
            const origAudio = await decodeCtx.decodeAudioData(videoBytes);
            const origMono = await resampleToMono(origAudio, sampleRate);
            const len = Math.min(totalSamples, origMono.length);
            for (let i = 0; i < len; i++) {
              mixSamples[i] += origMono[i] * origVol;
            }
          } catch {
            showToast("Audio original vidéo non décodable directement par ce navigateur (seules les voix doublées seront exportées).", "error");
          }
        }

        // Superposer chaque réplique doublée à son timecode exact
        const dubVol = Number(el.rngDubVoiceVol.value) / 100;
        for (const rc of renderedCues) {
          const startSample = Math.round(rc.startSec * sampleRate);
          for (let i = 0; i < rc.samples.length; i++) {
            const idx = startSample + i;
            if (idx < totalSamples) {
              mixSamples[idx] += rc.samples[i] * dubVol;
            }
          }
        }

        // Limiteur doux anti-saturation
        for (let i = 0; i < totalSamples; i++) {
          if (mixSamples[i] > 0.98) mixSamples[i] = 0.98;
          else if (mixSamples[i] < -0.98) mixSamples[i] = -0.98;
        }

        dubAudioBlob = encodeWavPcm16(mixSamples, sampleRate);
        dubAudioBuffer = await decodeCtx.decodeAudioData(await dubAudioBlob.arrayBuffer());
      } finally {
        await decodeCtx.close();
      }

      updateProgress(el.dubProgress, el.dubProgressPct, 100);
      el.btnPreviewDubSync.disabled = false;
      el.btnStopDubSync.disabled = false;
      el.btnExportDubAudio.disabled = false;
      el.btnExportDubVideo.disabled = false;

      setStatus(el.dubStatus, `Piste de doublage prête (${formatBytes(dubAudioBlob.size)}). Prévisualisez ou exportez la vidéo !`, "ok");
      showToast("Piste de doublage assemblée avec succès.", "ok");
    } catch (err) {
      updateProgress(el.dubProgress, el.dubProgressPct, 0);
      if (err.name === "AbortError") {
        setStatus(el.dubStatus, "Génération du doublage annulée.");
      } else {
        setStatus(el.dubStatus, err.message, "error");
        showToast(err.message, "error");
      }
    } finally {
      activeAbortController = null;
      el.btnGenerateDubTrack.disabled = false;
      el.btnCancelDub.disabled = true;
    }
  }

  function previewDubSync() {
    if (!dubAudioBlob || !videoObjectUrl) return;
    stopDubPreview();

    const dubUrl = URL.createObjectURL(dubAudioBlob);
    dubPreviewAudio = new Audio(dubUrl);
    el.dubVideoPlayer.muted = true;
    el.dubVideoPlayer.currentTime = 0;
    dubPreviewAudio.currentTime = 0;

    el.dubVideoPlayer.play();
    dubPreviewAudio.play();

    el.dubVideoPlayer.onended = () => stopDubPreview();
  }

  function stopDubPreview() {
    if (dubPreviewAudio) {
      dubPreviewAudio.pause();
      URL.revokeObjectURL(dubPreviewAudio.src);
      dubPreviewAudio = null;
    }
    el.dubVideoPlayer.pause();
    el.dubVideoPlayer.muted = false;
  }

  async function exportDubbedVideoWebm() {
    if (!dubAudioBuffer || !videoObjectUrl) return;
    if (typeof MediaRecorder === "undefined") {
      showToast("MediaRecorder n'est pas supporté par ce navigateur.", "error");
      return;
    }

    stopDubPreview();
    el.btnExportDubVideo.disabled = true;
    setStatus(el.dubStatus, "Rendu vidéo doublée (.webm) en cours — lecture temps réel jusqu'à la fin...");

    const video = el.dubVideoPlayer;
    const width = video.videoWidth || 1280;
    const height = video.videoHeight || 720;

    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext("2d");

    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    const audioCtx = new AudioCtx();
    const audioDest = audioCtx.createMediaStreamDestination();
    const audioSource = audioCtx.createBufferSource();
    audioSource.buffer = dubAudioBuffer;
    audioSource.connect(audioDest);

    const canvasStream = canvas.captureStream(30);
    const combinedStream = new MediaStream([
      ...canvasStream.getVideoTracks(),
      ...audioDest.stream.getAudioTracks()
    ]);

    const mimeType = MediaRecorder.isTypeSupported("video/webm;codecs=vp9,opus")
      ? "video/webm;codecs=vp9,opus"
      : "video/webm";

    const recorder = new MediaRecorder(combinedStream, { mimeType });
    const chunks = [];
    recorder.ondataavailable = (e) => {
      if (e.data && e.data.size > 0) chunks.push(e.data);
    };

    let animId = 0;
    const drawFrame = () => {
      ctx.drawImage(video, 0, 0, width, height);
      if (video.duration > 0) {
        const pct = Math.min(99, Math.round((video.currentTime / video.duration) * 100));
        updateProgress(el.dubProgress, el.dubProgressPct, pct);
      }
      if (!video.paused && !video.ended) {
        animId = requestAnimationFrame(drawFrame);
      }
    };

    recorder.onstop = async () => {
      cancelAnimationFrame(animId);
      await audioCtx.close();
      video.muted = false;
      const webmBlob = new Blob(chunks, { type: mimeType });
      updateProgress(el.dubProgress, el.dubProgressPct, 100);
      triggerDownload(webmBlob, `video_doublee_${timestamp()}.webm`);
      setStatus(el.dubStatus, `Vidéo doublée exportée (${formatBytes(webmBlob.size)}).`, "ok");
      showToast("Vidéo doublée (.webm) exportée !", "ok");
      el.btnExportDubVideo.disabled = false;
    };

    video.muted = true;
    video.currentTime = 0;
    recorder.start(250);
    audioSource.start(0);
    await video.play();
    animId = requestAnimationFrame(drawFrame);

    video.onended = () => {
      audioSource.stop();
      if (recorder.state !== "inactive") recorder.stop();
    };
  }

  // --- Onglet 5 : Lab Audio & Mastering (Web Audio DSP) ---

  async function onLabAudioFileSelected(event) {
    const file = event.target.files?.[0];
    if (!file) return;
    await sendBlobToLab(file, file.name, false);
    event.target.value = "";
  }

  async function sendBlobToLab(blob, label, autoSwitch = true) {
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    const ctx = new AudioCtx();
    try {
      const arrayBuf = await blob.arrayBuffer();
      labSourceBuffer = await ctx.decodeAudioData(arrayBuf);
      labSourceLabel = label;

      el.labSourceInfo.textContent = `Source : ${label} (${labSourceBuffer.sampleRate} Hz, ${labSourceBuffer.numberOfChannels} ch)`;
      el.labDurationInfo.textContent = `${labSourceBuffer.duration.toFixed(2)} s`;
      el.btnApplyDsp.disabled = false;

      drawWaveform(labSourceBuffer);
      if (autoSwitch) switchTab("audiolab");
      setStatus(el.labStatus, `Piste « ${label} » chargée. Ajustez vos effets puis cliquez sur Appliquer le mastering.`, "ok");
      showToast(`« ${label} » chargé dans le Lab Audio.`, "ok");
    } catch (err) {
      showToast(`Impossible de décoder l'audio : ${err.message}`, "error");
    } finally {
      await ctx.close();
    }
  }

  async function onBgmFileSelected(event) {
    const file = event.target.files?.[0];
    if (!file) return;
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    const ctx = new AudioCtx();
    try {
      labBgmBuffer = await ctx.decodeAudioData(await file.arrayBuffer());
      el.lblBgmName.textContent = `Musique chargée : ${file.name} (${labBgmBuffer.duration.toFixed(1)} s)`;
      el.btnClearBgm.classList.remove("hidden");
      showToast(`Musique « ${file.name} » prête pour le mixage.`, "ok");
    } catch (err) {
      showToast(`Audio BGM non supporté : ${err.message}`, "error");
    } finally {
      await ctx.close();
      event.target.value = "";
    }
  }

  function applyDspPreset(preset) {
    const presets = {
      flat: { speed: 1, bass: 0, mid: 0, treble: 0, reverb: 0, comp: false },
      podcast: { speed: 1, bass: 3, mid: 2, treble: 4, reverb: 0, comp: true },
      warm: { speed: 0.95, bass: 6, mid: -1, treble: -2, reverb: 10, comp: true },
      radio: { speed: 1.05, bass: -10, mid: 8, treble: -8, reverb: 4, comp: true },
      cinema: { speed: 0.95, bass: 5, mid: 0, treble: 2, reverb: 28, comp: true }
    };
    const p = presets[preset] || presets.flat;
    el.dspSpeed.value = p.speed;
    el.dspBass.value = p.bass;
    el.dspMid.value = p.mid;
    el.dspTreble.value = p.treble;
    el.dspReverb.value = p.reverb;
    el.dspCompressor.checked = p.comp;

    el.lblDspSpeed.textContent = `${p.speed.toFixed(2)}x`;
    el.lblDspBass.textContent = `${p.bass} dB`;
    el.lblDspMid.textContent = `${p.mid} dB`;
    el.lblDspTreble.textContent = `${p.treble} dB`;
    el.lblDspReverb.textContent = `${p.reverb}%`;
  }

  async function onApplyDsp() {
    if (!labSourceBuffer) return;

    el.btnApplyDsp.disabled = true;
    setStatus(el.labStatus, "Traitement Web Audio DSP en cours...");

    try {
      const sampleRate = 44100;
      const speed = Number(el.dspSpeed.value) || 1;
      const reverbMix = (Number(el.dspReverb.value) || 0) / 100;
      const bgmVol = (Number(el.dspBgmVolume.value) || 0) / 100;

      // 1. Découpe optionnelle des silences début/fin
      let workingBuffer = labSourceBuffer;
      if (el.dspTrimSilence.checked) {
        workingBuffer = trimBufferSilence(workingBuffer, 0.01);
      }

      const outDuration = Math.max(0.1, workingBuffer.duration / speed + (reverbMix > 0 ? 0.6 : 0));
      const outLength = Math.ceil(outDuration * sampleRate);
      const offline = new OfflineAudioContext(1, outLength, sampleRate);

      // Source voix
      const src = offline.createBufferSource();
      src.buffer = workingBuffer;
      src.playbackRate.value = speed;

      // EQ 3 bandes
      const bass = offline.createBiquadFilter();
      bass.type = "lowshelf";
      bass.frequency.value = 120;
      bass.gain.value = Number(el.dspBass.value) || 0;

      const mid = offline.createBiquadFilter();
      mid.type = "peaking";
      mid.frequency.value = 1200;
      mid.Q.value = 1.0;
      mid.gain.value = Number(el.dspMid.value) || 0;

      const treble = offline.createBiquadFilter();
      treble.type = "highshelf";
      treble.frequency.value = 6000;
      treble.gain.value = Number(el.dspTreble.value) || 0;

      let voiceTail = treble;
      src.connect(bass);
      bass.connect(mid);
      mid.connect(treble);

      // Compresseur dynamique
      if (el.dspCompressor.checked) {
        const comp = offline.createDynamicsCompressor();
        comp.threshold.value = -18;
        comp.knee.value = 18;
        comp.ratio.value = 4;
        comp.attack.value = 0.005;
        comp.release.value = 0.15;
        voiceTail.connect(comp);
        voiceTail = comp;
      }

      // Réverbération (Dry/Wet Convolver)
      if (reverbMix > 0) {
        const dryGain = offline.createGain();
        dryGain.gain.value = 1 - reverbMix * 0.45;
        const wetGain = offline.createGain();
        wetGain.gain.value = reverbMix;

        const convolver = offline.createConvolver();
        convolver.buffer = createImpulseResponse(offline, 1.1, 2.8);

        voiceTail.connect(dryGain);
        voiceTail.connect(convolver);
        convolver.connect(wetGain);
        dryGain.connect(offline.destination);
        wetGain.connect(offline.destination);
      } else {
        voiceTail.connect(offline.destination);
      }

      src.start(0);

      // Musique de fond bouclée + fade-out
      if (labBgmBuffer && bgmVol > 0) {
        const bgmSrc = offline.createBufferSource();
        bgmSrc.buffer = labBgmBuffer;
        bgmSrc.loop = true;

        const bgmGain = offline.createGain();
        bgmGain.gain.setValueAtTime(0.001, 0);
        bgmGain.gain.linearRampToValueAtTime(bgmVol, Math.min(0.8, outDuration * 0.2));
        bgmGain.gain.setValueAtTime(bgmVol, Math.max(0, outDuration - 0.8));
        bgmGain.gain.linearRampToValueAtTime(0.001, outDuration);

        bgmSrc.connect(bgmGain);
        bgmGain.connect(offline.destination);
        bgmSrc.start(0);
      }

      const rendered = await offline.startRendering();
      const samples = rendered.getChannelData(0);

      if (el.dspNormalize.checked) {
        normalizeSamplesInPlace(samples, 0.891);
      }

      labMasterBlob = encodeWavPcm16(samples, sampleRate);
      if (labMasterUrl) URL.revokeObjectURL(labMasterUrl);
      labMasterUrl = URL.createObjectURL(labMasterBlob);

      el.labAudioPlayer.src = labMasterUrl;
      el.btnLabDownload.disabled = false;
      el.labDurationInfo.textContent = `${rendered.duration.toFixed(2)} s`;
      drawWaveform(rendered);
      await el.labAudioPlayer.play().catch(() => {});

      setStatus(el.labStatus, `Mastering appliqué (${formatBytes(labMasterBlob.size)}).`, "ok");
      showToast("Mastering audio terminé !", "ok");
    } catch (err) {
      setStatus(el.labStatus, `Erreur DSP : ${err.message}`, "error");
      showToast(err.message, "error");
    } finally {
      el.btnApplyDsp.disabled = false;
    }
  }

  function createImpulseResponse(ctx, durationSec, decay) {
    const length = Math.floor(ctx.sampleRate * durationSec);
    const impulse = ctx.createBuffer(1, length, ctx.sampleRate);
    const data = impulse.getChannelData(0);
    for (let i = 0; i < length; i++) {
      data[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / length, decay);
    }
    return impulse;
  }

  function trimBufferSilence(audioBuffer, threshold = 0.01) {
    const channel = audioBuffer.getChannelData(0);
    let start = 0;
    let end = channel.length - 1;
    while (start < end && Math.abs(channel[start]) < threshold) start++;
    while (end > start && Math.abs(channel[end]) < threshold) end--;

    const pad = Math.floor(audioBuffer.sampleRate * 0.04);
    start = Math.max(0, start - pad);
    end = Math.min(channel.length - 1, end + pad);

    const len = Math.max(1, end - start + 1);
    const ctx = new OfflineAudioContext(1, len, audioBuffer.sampleRate);
    const trimmed = ctx.createBuffer(1, len, audioBuffer.sampleRate);
    trimmed.copyToChannel(channel.subarray(start, start + len), 0);
    return trimmed;
  }

  function drawEmptyWaveform() {
    const canvas = el.labWaveformCanvas;
    const ctx = canvas.getContext("2d");
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.strokeStyle = "#94a3b8";
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.moveTo(0, canvas.height / 2);
    ctx.lineTo(canvas.width, canvas.height / 2);
    ctx.stroke();
  }

  function drawWaveform(audioBuffer) {
    const canvas = el.labWaveformCanvas;
    const ctx = canvas.getContext("2d");
    const data = audioBuffer.getChannelData(0);
    const w = canvas.width;
    const h = canvas.height;
    const step = Math.max(1, Math.floor(data.length / w));
    const amp = h / 2;

    ctx.clearRect(0, 0, w, h);
    const isDark = document.documentElement.getAttribute("data-theme") === "dark";
    ctx.fillStyle = isDark ? "#818cf8" : "#4f46e5";

    for (let i = 0; i < w; i++) {
      let min = 1.0;
      let max = -1.0;
      const start = i * step;
      for (let j = 0; j < step && start + j < data.length; j++) {
        const v = data[start + j];
        if (v < min) min = v;
        if (v > max) max = v;
      }
      const y = (1 + min) * amp;
      const barH = Math.max(2, (max - min) * amp);
      ctx.fillRect(i, y, 1, barH);
    }
  }

  // --- Client API Fish Audio ---

  function getActiveModel() {
    return el.modelSelect.value.trim() || DEFAULT_MODEL;
  }

  async function synthesizeSpeech({ text, referenceId, format = "wav", signal }) {
    const apiKey = el.apiKey.value.trim();
    if (!apiKey) {
      toggleSettingsDrawer(true);
      el.apiKey.focus();
      throw new Error("Clé API Fish Audio manquante. Renseignez-la dans Paramètres API.");
    }

    const model = getActiveModel();
    const configuredEndpoint = el.endpointUrl.value.trim() || DEFAULT_ENDPOINT;

    const payload = { text, format, model };
    if (referenceId) payload.reference_id = referenceId;

    const requestInit = {
      method: "POST",
      headers: {
        "Authorization": `Bearer ${apiKey}`,
        "Content-Type": "application/json",
        "model": model
      },
      body: JSON.stringify(payload),
      signal
    };

    let response;
    try {
      response = await fetch(configuredEndpoint, requestInit);
    } catch (err) {
      if (err.name === "AbortError") throw err;

      // Si ouvert depuis file:// ou bloqué par CORS, tente automatiquement le proxy local s'il tourne
      if (configuredEndpoint === FISH_API_URL) {
        try {
          response = await fetch(LOCAL_PROXY_URL, requestInit);
        } catch (proxyErr) {
          if (proxyErr.name === "AbortError") throw proxyErr;
          throw new Error(
            "Requête bloquée par CORS du navigateur. Double-cliquez sur « web/Lancer-Studio-Web.bat » pour ouvrir la version web avec son proxy local intégré."
          );
        }
      } else {
        throw new Error(
          `Impossible de joindre l'endpoint (${err.message}). Vérifiez que « web/Lancer-Studio-Web.bat » est bien lancé.`
        );
      }
    }

    if (!response.ok) {
      const errorText = await response.text().catch(() => "");
      throw new Error(
        errorText
          ? `Erreur Fish Audio (${response.status}) : ${errorText}`
          : `Erreur HTTP ${response.status} lors de l'appel à Fish Audio.`
      );
    }

    const rawBuffer = await response.arrayBuffer();
    return sanitizeWavArrayBuffer(rawBuffer);
  }

  function sanitizeWavArrayBuffer(arrayBuffer) {
    if (!arrayBuffer || arrayBuffer.byteLength < 44) return arrayBuffer;
    const bytes = new Uint8Array(arrayBuffer);
    const isRiff =
      bytes[0] === 0x52 && bytes[1] === 0x49 && bytes[2] === 0x46 && bytes[3] === 0x46 &&
      bytes[8] === 0x57 && bytes[9] === 0x41 && bytes[10] === 0x56 && bytes[11] === 0x45;
    if (!isRiff) return arrayBuffer;

    const view = new DataView(arrayBuffer);
    const expectedRiffSize = arrayBuffer.byteLength - 8;
    const riffSize = view.getUint32(4, true);
    if (riffSize === 0xffffffff || riffSize === 0 || riffSize > expectedRiffSize) {
      view.setUint32(4, expectedRiffSize, true);
    }

    let offset = 12;
    while (offset + 8 <= arrayBuffer.byteLength) {
      const id = String.fromCharCode(bytes[offset], bytes[offset + 1], bytes[offset + 2], bytes[offset + 3]);
      const chunkSize = view.getUint32(offset + 4, true);
      const maxRem = arrayBuffer.byteLength - (offset + 8);
      if (id === "data") {
        if (chunkSize === 0xffffffff || chunkSize === 0 || chunkSize > maxRem) {
          view.setUint32(offset + 4, maxRem, true);
        }
        break;
      }
      if (chunkSize > maxRem) break;
      offset += 8 + chunkSize + (chunkSize & 1);
    }
    return arrayBuffer;
  }

  // --- Utilitaires Audio & WAV ---

  async function mergeAudioSegmentsToWav(segments, normalize = false) {
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    const decodeCtx = new AudioCtx();
    const targetSampleRate = 44100;

    try {
      const decodedChunks = [];
      let totalSamples = 0;

      for (const seg of segments) {
        const audioBuf = await decodeCtx.decodeAudioData(seg.arrayBuffer.slice(0));
        const monoResampled = await resampleToMono(audioBuf, targetSampleRate);
        const silenceSamples = Math.round((targetSampleRate * seg.silenceAfterMs) / 1000);

        decodedChunks.push({ samples: monoResampled, silenceSamples });
        totalSamples += monoResampled.length + silenceSamples;
      }

      const merged = new Float32Array(totalSamples);
      let offset = 0;
      for (const chunk of decodedChunks) {
        merged.set(chunk.samples, offset);
        offset += chunk.samples.length + chunk.silenceSamples;
      }

      if (normalize) {
        normalizeSamplesInPlace(merged, 0.891);
      }

      return encodeWavPcm16(merged, targetSampleRate);
    } finally {
      await decodeCtx.close();
    }
  }

  function normalizeSamplesInPlace(samples, targetPeak = 0.891) {
    let peak = 0;
    for (let i = 0; i < samples.length; i++) {
      const abs = Math.abs(samples[i]);
      if (abs > peak) peak = abs;
    }
    if (peak > 0.0001) {
      const gain = targetPeak / peak;
      for (let i = 0; i < samples.length; i++) {
        samples[i] = Math.max(-1, Math.min(1, samples[i] * gain));
      }
    }
  }

  async function resampleToMono(audioBuffer, targetRate) {
    const duration = audioBuffer.duration;
    const targetLength = Math.max(1, Math.ceil(duration * targetRate));
    const offline = new OfflineAudioContext(1, targetLength, targetRate);

    const src = offline.createBufferSource();
    src.buffer = audioBuffer;
    src.connect(offline.destination);
    src.start(0);

    const rendered = await offline.startRendering();
    return rendered.getChannelData(0);
  }

  function encodeWavPcm16(floatSamples, sampleRate) {
    const buffer = new ArrayBuffer(44 + floatSamples.length * 2);
    const view = new DataView(buffer);

    writeAscii(view, 0, "RIFF");
    view.setUint32(4, 36 + floatSamples.length * 2, true);
    writeAscii(view, 8, "WAVE");
    writeAscii(view, 12, "fmt ");
    view.setUint32(16, 16, true);
    view.setUint16(20, 1, true);
    view.setUint16(22, 1, true);
    view.setUint32(24, sampleRate, true);
    view.setUint32(28, sampleRate * 2, true);
    view.setUint16(32, 2, true);
    view.setUint16(34, 16, true);
    writeAscii(view, 36, "data");
    view.setUint32(40, floatSamples.length * 2, true);

    let offset = 44;
    for (let i = 0; i < floatSamples.length; i++) {
      const clamped = Math.max(-1, Math.min(1, floatSamples[i]));
      view.setInt16(offset, clamped < 0 ? clamped * 0x8000 : clamped * 0x7fff, true);
      offset += 2;
    }

    return new Blob([buffer], { type: "audio/wav" });
  }

  function writeAscii(view, offset, str) {
    for (let i = 0; i < str.length; i++) {
      view.setUint8(offset + i, str.charCodeAt(i));
    }
  }

  // --- Utilitaires UI ---

  function buildVoiceSelect(selectedId, onChange) {
    const select = document.createElement("select");
    const emptyOpt = document.createElement("option");
    emptyOpt.value = "";
    emptyOpt.textContent = "-- Sélectionner --";
    select.appendChild(emptyOpt);

    voices.forEach((v) => {
      const opt = document.createElement("option");
      opt.value = v.id;
      opt.textContent = v.name;
      select.appendChild(opt);
    });
    select.value = selectedId || "";
    select.addEventListener("change", () => onChange(select.value));
    return select;
  }

  function showToast(message, kind = "") {
    const toast = document.createElement("div");
    toast.className = `toast${kind ? ` ${kind}` : ""}`;
    toast.textContent = message;
    el.toastContainer.appendChild(toast);
    setTimeout(() => toast.remove(), 3800);
  }

  function getInitials(name) {
    const parts = String(name || "").trim().split(/\s+/);
    if (parts.length === 0 || !parts[0]) return "?";
    return parts.length === 1
      ? parts[0].slice(0, 2).toUpperCase()
      : (parts[0][0] + parts[1][0]).toUpperCase();
  }

  function insertAtCursor(textarea, text) {
    const start = textarea.selectionStart ?? textarea.value.length;
    const end = textarea.selectionEnd ?? start;
    const before = textarea.value.slice(0, start);
    const after = textarea.value.slice(end);
    textarea.value = before + text + after;
    const caret = start + text.length;
    textarea.setSelectionRange(caret, caret);
    textarea.focus();
  }

  function setStatus(node, message, kind = "") {
    node.textContent = message;
    node.className = `status-text${kind ? ` ${kind}` : ""}`;
  }

  function updateProgress(barEl, labelEl, percent) {
    barEl.value = percent;
    labelEl.textContent = `${percent}%`;
  }

  function triggerDownload(blob, filename) {
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  function formatBytes(bytes) {
    if (bytes < 1024) return `${bytes} o`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} Ko`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} Mo`;
  }

  function timestamp() {
    const d = new Date();
    const pad = (n) => String(n).padStart(2, "0");
    return `${d.getFullYear()}${pad(d.getMonth() + 1)}${pad(d.getDate())}_${pad(d.getHours())}${pad(d.getMinutes())}${pad(d.getSeconds())}`;
  }

  function generateId() {
    return typeof crypto !== "undefined" && crypto.randomUUID
      ? crypto.randomUUID().replaceAll("-", "")
      : `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 10)}`;
  }
})();

(() => {
  'use strict';

  /* ========================================================================
     1. Dynamic Live Enterprise Code Reformer (POST /api/enterprise)
     ======================================================================== */
  const LIVE_TYPING_DEBOUNCE_MS = 550;
  const LIVE_PASTE_DELAY_MS = 40;
  const REQUEST_TIMEOUT_MS = 45_000;

  let targetLanguage = 'typescript';
  let hfConfiguredOnBackend = false;
  let configuredModelName = 'Hugging Face';
  let liveTimerId = null;
  let pasteJustTriggered = false;
  let activeController = null;
  let lastEvaluatedSignature = '';

  const statusBadge = document.getElementById('engine-status-badge');
  const enterpriseForm = document.getElementById('enterprise-form');
  const sourceTextarea = document.getElementById('source-code-input');
  const liveSyncPill = document.getElementById('live-sync-pill');
  const charCount = document.getElementById('char-count');
  const bloatSelect = document.getElementById('bloat-level');
  const submitBtn = document.getElementById('enterprise-submit-btn');

  const reformerResult = document.getElementById('reformer-result');
  const srStatus = document.getElementById('reformer-sr-status');
  const warningBox = document.getElementById('reformer-warning');
  const detectedLangLabel = document.getElementById('detected-lang-label');
  const verdictStamp = document.getElementById('verdict-stamp');
  const roastText = document.getElementById('roast-text');
  const mLoc = document.getElementById('m-loc');
  const mLatency = document.getElementById('m-latency');
  const mAws = document.getElementById('m-aws');
  const mScore = document.getElementById('m-score');
  const codeFigure = document.getElementById('reformer-code-figure');
  const codeFilename = document.getElementById('code-filename');
  const reformerCode = document.getElementById('reformer-code');
  const copyCodeBtn = document.getElementById('copy-code-btn');
  const nitpicksPanel = document.getElementById('nitpicks-panel');
  const nitpicksSourceBadge = document.getElementById('nitpicks-source-badge');
  const nitpicksList = document.getElementById('nitpicks-list');

  function updateCharCount() {
    const len = sourceTextarea.value.length;
    charCount.textContent = `${len.toLocaleString()} / 8,000 chars`;
  }

  function detectLanguageClientSide(code) {
    const lower = code.toLowerCase();
    if (lower.includes('_mm256_') || lower.includes('_mm512_') || lower.includes('immintrin')) {
      return 'C++ / SIMD INTRINSICS';
    }
    if (/\b(mov|eax|rax|rbx|rcx|rdx|xmm0|syscall)\b/.test(lower) && !lower.includes('function')) {
      return 'RAW ASSEMBLY';
    }
    if (lower.includes('fn ') && (lower.includes('->') || lower.includes('&[') || lower.includes('pub fn') || lower.includes('let mut'))) {
      return 'RUST';
    }
    if (lower.includes('#include') || lower.includes('std::') || lower.includes('constexpr')) {
      return 'MODERN C++';
    }
    if (lower.includes('malloc(') || lower.includes('typedef struct') || lower.includes('size_t ')) {
      return 'RAW C';
    }
    if (lower.includes('namespace ') || lower.includes('using system') || lower.includes('public class ')) {
      return 'C# / JAVA';
    }
    if (lower.includes('func ') && (lower.includes(':=') || lower.includes('package '))) {
      return 'GO';
    }
    if (/\bselect\b[\s\S]+\bfrom\b/.test(lower)) {
      return 'RAW SQL';
    }
    if (lower.includes('def ') && lower.includes(':')) {
      return 'PYTHON';
    }
    if (lower.includes('const ') || lower.includes('function ') || lower.includes('=>') || lower.includes('interface ')) {
      return 'JS / TYPESCRIPT';
    }
    return 'NON-CERTIFIED CODE';
  }

  function setLivePill(state, text) {
    if (!liveSyncPill) return;
    liveSyncPill.dataset.state = state;
    liveSyncPill.textContent = text;
  }

  function resetToIdleState() {
    if (liveTimerId) {
      clearTimeout(liveTimerId);
      liveTimerId = null;
    }
    if (activeController) {
      activeController.abort();
      activeController = null;
    }
    lastEvaluatedSignature = '';
    reformerResult.removeAttribute('aria-busy');
    warningBox.hidden = true;
    setLivePill('idle', 'LIVE ON PASTE');

    detectedLangLabel.textContent = 'AWAITING CODE PASTE';
    verdictStamp.textContent = 'STANDBY';
    verdictStamp.className = 'stamp stamp-neutral';
    roastText.textContent =
      'Paste or type any code snippet above — our Principal Architecture Engine will evaluate its readability live, refactor it into clean TypeScript or Python, and provide actionable PR review nitpicks via Hugging Face.';

    mLoc.textContent = '—';
    mLatency.textContent = '—';
    mAws.textContent = '—';
    mScore.textContent = '—';

    codeFigure.hidden = true;
    reformerCode.textContent = '';
    nitpicksPanel.hidden = true;
    nitpicksList.replaceChildren();
  }

  function showInstantLivePreview(code) {
    const trimmed = code.trim();
    if (!trimmed) return;
    const loc = trimmed.replace(/\r\n/g, '\n').split('\n').length;
    const quickLang = detectLanguageClientSide(trimmed);
    detectedLangLabel.textContent = `SCANNING ${quickLang} (${loc} LOC) → ${targetLanguage.toUpperCase()}…`;
    verdictStamp.textContent = hfConfiguredOnBackend ? 'QUERYING HUGGING FACE…' : 'AUDITING LIVE…';
    verdictStamp.className = 'stamp stamp-neutral';
    mLoc.textContent = `${loc} → …`;
    setLivePill('analyzing', hfConfiguredOnBackend ? 'FETCHING HF NITPICKS…' : 'ANALYZING LIVE…');
  }

  async function checkBackendHealth() {
    try {
      const resp = await fetch('/api/health');
      if (!resp.ok) throw new Error('Health check failed');
      const data = await resp.json();
      hfConfiguredOnBackend = Boolean(data.huggingFaceConfigured);
      configuredModelName = data.model || 'Hugging Face';
      if (hfConfiguredOnBackend) {
        statusBadge.textContent = `HF AI ONLINE · ${configuredModelName}`;
        statusBadge.className = 'stamp stamp-green';
      } else {
        statusBadge.textContent = 'LIVE LOCAL MODE (SET HF_TOKEN FOR HUGGING FACE AI)';
        statusBadge.className = 'stamp stamp-neutral';
      }
    } catch {
      statusBadge.textContent = 'BACKEND OFFLINE';
      statusBadge.className = 'stamp stamp-red';
    }
  }

  function buildNitpickElements(data) {
    const structured = Array.isArray(data.nitpicks) ? data.nitpicks : [];
    if (structured.length > 0) {
      return structured.map((item) => {
        const li = document.createElement('li');
        li.className = 'nitpick-item';

        const meta = document.createElement('div');
        meta.className = 'nitpick-meta';

        const sev = document.createElement('span');
        const sevText = (item.severity || 'NIT').toUpperCase();
        sev.className = 'nitpick-severity';
        sev.dataset.severity = sevText;
        sev.textContent = sevText;
        meta.appendChild(sev);

        if (item.target) {
          const sep = document.createElement('span');
          sep.setAttribute('aria-hidden', 'true');
          sep.textContent = '·';
          const targetEl = document.createElement('span');
          targetEl.className = 'nitpick-target';
          targetEl.textContent = item.target;
          meta.append(sep, targetEl);
        }

        const comment = document.createElement('p');
        comment.className = 'nitpick-comment';
        comment.textContent = item.comment || '';

        li.append(meta, comment);
        return li;
      });
    }

    const legacy = Array.isArray(data.prComments) ? data.prComments : [];
    return legacy.map((text) => {
      const li = document.createElement('li');
      li.className = 'nitpick-item';
      const p = document.createElement('p');
      p.className = 'nitpick-comment';
      p.textContent = text;
      li.appendChild(p);
      return li;
    });
  }

  function renderEnterpriseResponse(data) {
    if (data.warning) {
      warningBox.textContent = data.warning;
      warningBox.hidden = false;
    } else {
      warningBox.hidden = true;
    }

    const isHf = data.poweredBy === 'huggingface';
    setLivePill('ready', isHf ? 'LIVE · HUGGING FACE' : 'LIVE · LOCAL HEURISTICS');

    detectedLangLabel.textContent = `DETECTED: ${(data.detectedLanguage || 'NON-STANDARD CODE').toUpperCase()} → MODERNIZED TO ${(data.targetLanguage || targetLanguage).toUpperCase()}`;
    verdictStamp.textContent = data.verdictStamp || 'PR REJECTED';
    verdictStamp.className = 'stamp stamp-red';
    roastText.textContent = data.roast || '';

    const metrics = data.metrics || {};
    mLoc.textContent = `${metrics.locBefore || '?'} → ${metrics.locAfter || '?'}`;
    mLatency.textContent = `${metrics.latencyBefore || '0.001 ms'} → ${metrics.latencyAfter || '1,800 ms'}`;
    mAws.textContent = metrics.estimatedMonthlyAwsSpend || '$48,000';
    mScore.textContent = metrics.cultureScore || '100% (CERTIFIED)';

    const nitpickNodes = buildNitpickElements(data);
    if (nitpickNodes.length > 0) {
      nitpicksList.replaceChildren(...nitpickNodes);
      if (nitpicksSourceBadge) {
        nitpicksSourceBadge.textContent = isHf
          ? `HUGGING FACE · ${data.model || configuredModelName}`
          : 'LOCAL ANALYZER · AWAITING HF_TOKEN';
        nitpicksSourceBadge.className = isHf ? 'stamp stamp-green' : 'stamp stamp-neutral';
      }
      nitpicksPanel.hidden = false;
    } else {
      nitpicksList.replaceChildren();
      nitpicksPanel.hidden = true;
    }

    if (data.enterprisedCode) {
      codeFilename.textContent =
        data.filename || (targetLanguage === 'python' ? 'enterprise_service.py' : 'EnterpriseService.ts');
      reformerCode.textContent = data.enterprisedCode;
      codeFigure.hidden = false;
    } else {
      codeFigure.hidden = true;
    }

    if (srStatus) {
      srStatus.textContent = `Audit complete: ${data.verdictStamp || 'PR Rejected'}. ${nitpickNodes.length} review nitpicks generated.`;
    }
  }

  function createRequestSignal(controller) {
    if (typeof AbortSignal !== 'undefined' && typeof AbortSignal.any === 'function' && typeof AbortSignal.timeout === 'function') {
      return AbortSignal.any([controller.signal, AbortSignal.timeout(REQUEST_TIMEOUT_MS)]);
    }
    return controller.signal;
  }

  async function runEnterpriseReformer({ force = false } = {}) {
    const code = sourceTextarea.value.trim();
    if (!code) {
      resetToIdleState();
      return;
    }

    if (code.length > 8000) {
      warningBox.textContent = 'Code snippet exceeds 8,000 characters. Please split it into 14 microservices first.';
      warningBox.hidden = false;
      setLivePill('analyzing', 'OVER 8,000 CHAR LIMIT');
      return;
    }

    const bloatLevel = Number(bloatSelect.value);
    const signature = `${targetLanguage}:${bloatLevel}:${code}`;
    if (!force && signature === lastEvaluatedSignature) {
      return;
    }

    if (liveTimerId) {
      clearTimeout(liveTimerId);
      liveTimerId = null;
    }
    if (activeController) {
      activeController.abort();
    }

    const controller = new AbortController();
    activeController = controller;
    lastEvaluatedSignature = signature;

    showInstantLivePreview(code);
    reformerResult.setAttribute('aria-busy', 'true');
    submitBtn.disabled = true;
    submitBtn.textContent = 'Validating Architecture…';

    try {
      const resp = await fetch('/api/enterprise', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          code,
          targetLanguage,
          bloatLevel
        }),
        signal: createRequestSignal(controller)
      });

      const rawText = await resp.text();
      let data = {};
      if (rawText) {
        try {
          data = JSON.parse(rawText);
        } catch {
          throw new Error(`Unexpected response from server (HTTP ${resp.status}).`);
        }
      }

      if (!resp.ok) {
        throw new Error(data.error || `Request failed with HTTP ${resp.status}`);
      }

      if (activeController === controller) {
        renderEnterpriseResponse(data);
      }
    } catch (err) {
      if (err && (err.name === 'AbortError' || controller.signal.aborted)) {
        return;
      }
      lastEvaluatedSignature = '';
      const msg =
        err && err.name === 'TimeoutError'
          ? 'Hugging Face request timed out after 45s. Try again or paste a smaller microservice.'
          : (err && err.message) || 'Could not reach /api/enterprise.';
      warningBox.textContent = msg;
      warningBox.hidden = false;
      setLivePill('idle', 'RETRY AVAILABLE');
    } finally {
      if (activeController === controller) {
        activeController = null;
        reformerResult.removeAttribute('aria-busy');
        submitBtn.disabled = false;
        submitBtn.textContent = 'Validate & Modernize';
      }
    }
  }

  function scheduleLiveRun(delayMs) {
    if (liveTimerId) {
      clearTimeout(liveTimerId);
    }
    const code = sourceTextarea.value.trim();
    if (!code) {
      resetToIdleState();
      return;
    }
    showInstantLivePreview(code);
    liveTimerId = setTimeout(() => {
      liveTimerId = null;
      runEnterpriseReformer();
    }, delayMs);
  }

  // Immediate live evaluation when a user pastes code
  sourceTextarea.addEventListener('paste', () => {
    pasteJustTriggered = true;
    setTimeout(() => {
      pasteJustTriggered = false;
      updateCharCount();
      scheduleLiveRun(LIVE_PASTE_DELAY_MS);
    }, 0);
  });

  // Debounced live evaluation as a user types or edits
  sourceTextarea.addEventListener('input', () => {
    updateCharCount();
    if (pasteJustTriggered) return;
    scheduleLiveRun(LIVE_TYPING_DEBOUNCE_MS);
  });

  // Re-evaluate live when switching approved target language
  document.querySelectorAll('[data-target-lang]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const nextLang = btn.dataset.targetLang;
      if (!nextLang) return;
      targetLanguage = nextLang;
      document.querySelectorAll('[data-target-lang]').forEach((b) => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
      if (sourceTextarea.value.trim()) {
        runEnterpriseReformer();
      }
    });
  });

  // Re-evaluate live when changing Enterprise Bloat Tier
  bloatSelect.addEventListener('change', () => {
    if (sourceTextarea.value.trim()) {
      runEnterpriseReformer();
    }
  });

  // Explicit submit forces a fresh evaluation (e.g. re-rolling Hugging Face nitpicks)
  enterpriseForm.addEventListener('submit', (e) => {
    e.preventDefault();
    if (!sourceTextarea.value.trim()) {
      sourceTextarea.focus();
      return;
    }
    runEnterpriseReformer({ force: true });
  });

  copyCodeBtn.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(reformerCode.textContent);
      copyCodeBtn.textContent = 'Copied!';
      setTimeout(() => { copyCodeBtn.textContent = 'Copy Code'; }, 1600);
    } catch {
      copyCodeBtn.textContent = 'Select & Copy';
    }
  });

  updateCharCount();
  resetToIdleState();
  checkBackendHealth();

  /* ========================================================================
     2. Hall of Shame Category Filter
     ======================================================================== */
  const filterBtns = document.querySelectorAll('.filter-btn');
  const dossierCards = document.querySelectorAll('.dossier-card');

  filterBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const filter = btn.dataset.filter;
      filterBtns.forEach((b) => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });

      dossierCards.forEach((card) => {
        const categories = (card.dataset.category || '').split(' ');
        card.hidden = filter !== 'all' && !categories.includes(filter);
      });
    });
  });

  /* ========================================================================
     3. Constructive PR Coaching Assistant
     ======================================================================== */
  const PR_AUTHORS = {
    staff: '@alex-staff-architecture',
    agile: '@jordan-eng-velocity',
    clean: '@taylor-clean-code'
  };

  const PR_TEMPLATES = {
    rust: {
      staff: `Appreciate the effort you put into this prototype, though I'm going to request changes before we merge.\n\nIntroducing Rust lifetimes and manual ownership semantics into our stack creates a serious maintainability bottleneck. If only one person on a 16-engineer squad can read \`&'a mut\` signatures without fighting the compiler all afternoon, we've hurt the team even if RAM dropped.\n\nCompute is cheap; engineering hours aren't. Let's port this to TypeScript or Python with standard schema validation so anyone on the rotation can own and extend it cleanly.`,
      agile: `Hey! Flagging a quick delivery & onboarding concern on this PR.\n\nWhile the benchmark numbers look neat on paper, adopting a systems language mid-quarter introduces huge cognitive load and slows down sprint velocity for everyone picking up follow-up tickets. New hires shouldn't need to study memory ownership rules just to ship a product story.\n\nLet's keep our stack consistent and re-implement this in TypeScript or Python using our standard service template.`,
      clean: `Changes requested.\n\nRight now this logic relies on raw slice borrowing and concrete structs with no Dependency Injection seams or interface contracts. That makes isolated unit mocking painful and couples business intent to low-level memory layout.\n\nPlease refactor into clean TypeScript or Python behind an explicit Strategy interface and typed DTOs.`
    },
    simd: {
      staff: `Going to hold off on approving this one.\n\nCalls like \`_mm256_fmadd_ps\` and manual cache-line alignment read like assembly, not self-documenting business software. If throughput ever becomes an issue in production, the modern cloud-native answer is horizontal pod autoscaling—not coupling our codebase to CPU vector registers.\n\nLet's replace this loop with readable Python or TypeScript and let Kubernetes handle scale.`,
      agile: `Thanks for exploring performance here! That said, I'm requesting changes for team sustainability.\n\nHardware intrinsics aren't a shared skill across our product squads, which creates an immediate bus-factor risk during on-call incidents or future iterations. Developer velocity matters far more than shaving milliseconds off a background worker.\n\nLet's rewrite this using standard library collections or an established PyPI/npm package.`,
      clean: `Requesting changes on readability grounds.\n\nPacking eight floating-point operations into one hardware intrinsic obscures domain intent and violates Single Responsibility—data transformation, validation, and iteration are all tangled together for the sake of premature optimization.\n\nLet's model each record cleanly with a Pydantic BaseModel or Zod schema instead.`
    },
    cpp: {
      staff: `Really respect the technical depth here, but low-level C++ isn't the right tradeoff for a modern product org.\n\nManual lifetime reasoning, \`constexpr\` metaprogramming, and zero-allocation hot paths optimize for 1998 hardware constraints rather than 2026 engineering velocity. No user notices sub-millisecond latency, whereas every teammate feels the friction of reading low-level code.\n\nLet's migrate this module to managed TypeScript or Python where abstractions are explicit.`,
      agile: `Holding this PR for a quick alignment check.\n\nShipping custom C++ bypasses our standard TypeScript/Python developer tooling, lint pipelines, and hiring profile. When we optimize for fast delivery cycles, uniform high-level languages beat raw CPU speed every single time.\n\nLet's pair on moving this into our standard Python or TypeScript service scaffold.`,
      clean: `Changes requested.\n\nGood code shouldn't force the reader to think about stack vs. heap allocation just to understand a domain workflow. Let's decouple the business rules from hardware details using managed objects, constructor-injected dependencies, and clear interface boundaries.`
    },
    delete: {
      staff: `Whoa—holding off on this removal for now.\n\nThose Factory, Adapter, and Interface layers might look verbose when there's currently one provider, but they establish the architectural seams our org relies on as teams scale. Collapsing four decoupled layers into a single 25-line file removes the structure that keeps domain boundaries explicit.\n\nLet's restore the interface contracts and provider classes.`,
      agile: `Requesting changes here—removing shared abstraction layers in the middle of a feature ticket creates unestimated churn across neighboring modules and test suites.\n\nEven if direct function calls look shorter today, standardizing on our Factory/Service pattern keeps every repo predictable when engineers rotate between squads.`,
      clean: `Strongly requesting we keep these interfaces.\n\nCalling a concrete implementation directly without an interface and Factory provider tightly couples callers to implementation details and breaks strict SOLID inversion. Verbosity is a small price to pay for clean decoupling.`
    },
    sql: {
      staff: `Requesting changes on this raw SQL query.\n\nEmbedding a multi-join SQL string directly in application code bypasses our ORM entity layer, repository abstractions, and schema validation pipeline. Even if one query runs faster than hydrated ORM calls, readable domain models and database-agnostic abstractions are much safer long term.\n\nPlease express this through our standard Repository and DTO mappers.`,
      agile: `Quick maintainability note—not everyone picking up tickets in this repo is comfortable debugging hand-tuned SQL joins. Sticking strictly to our ORM methods and TypeScript/Python helper layers keeps the codebase approachable for the whole team and speeds up review cycles.`,
      clean: `Changes requested.\n\nSQL syntax inside a service file leaks persistence details straight into domain logic. Let's break this into composable Repository methods returning validated DTO envelopes so each step can be mocked cleanly in Jest or pytest.`
    }
  };

  const prForm = document.getElementById('pr-form');
  const offenseSelect = document.getElementById('offense-select');
  const customWrap = document.getElementById('custom-offense-wrap');
  const customInput = document.getElementById('custom-offense');
  const toneSelect = document.getElementById('tone-select');
  const prAuthor = document.getElementById('pr-author');
  const prOutput = document.getElementById('pr-output');
  const copyPrBtn = document.getElementById('copy-pr-btn');
  const copyStatus = document.getElementById('copy-status');

  function generateReview() {
    const offense = offenseSelect.value;
    const tone = toneSelect.value;
    prAuthor.textContent = PR_AUTHORS[tone];

    if (offense === 'custom') {
      const customText = customInput.value.trim() || 'wrote unabstracted, dependency-free code';
      const customReviews = {
        staff: `Thanks for putting this together! Going to request changes before merging.\n\nBecause this PR "${customText}", it introduces bespoke logic where we should be relying on clean interfaces, ecosystem libraries, and our standard TypeScript/Python patterns. Compute is cheap—let's optimize for team readability instead.`,
        agile: `Quick velocity & onboarding check! "${customText}" diverges from our shared stack conventions and increases cognitive load for teammates rotating onto this service next sprint. Let's refactor into standard TypeScript or Python patterns.`,
        clean: `Changes requested.\n\nSeeing that this PR "${customText}" leaves us without clear Dependency Injection seams, DTO validation schemas, or mockable interfaces. Please extract into a proper Service + Strategy provider.`
      };
      prOutput.textContent = customReviews[tone];
    } else {
      prOutput.textContent = PR_TEMPLATES[offense][tone];
    }
    copyStatus.textContent = '';
  }

  offenseSelect.addEventListener('change', () => {
    customWrap.hidden = offenseSelect.value !== 'custom';
    if (!customWrap.hidden) customInput.focus();
    generateReview();
  });

  toneSelect.addEventListener('change', generateReview);
  prForm.addEventListener('submit', (e) => { e.preventDefault(); generateReview(); });

  copyPrBtn.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(prOutput.textContent);
      copyStatus.textContent = 'Feedback copied to clipboard.';
    } catch {
      copyStatus.textContent = 'Select and copy the feedback above.';
    }
  });

  generateReview();

  /* ========================================================================
     4. FAQ Accordion Expand/Collapse All
     ======================================================================== */
  const toggleAllBtn = document.getElementById('toggle-all-faq');
  const faqAccordion = document.getElementById('faq-accordion');

  function syncToggleAllState() {
    const items = faqAccordion.querySelectorAll(':scope > details');
    const allOpen = Array.prototype.every.call(items, (d) => d.open);
    toggleAllBtn.setAttribute('aria-expanded', String(allOpen));
  }

  toggleAllBtn.addEventListener('click', () => {
    const expand = toggleAllBtn.getAttribute('aria-expanded') !== 'true';
    for (const details of faqAccordion.querySelectorAll(':scope > details')) {
      details.open = expand;
    }
    syncToggleAllState();
  });

  faqAccordion.addEventListener('toggle', (e) => {
    if (e.target.matches('#faq-accordion > details')) syncToggleAllState();
  }, { capture: true });

  /* ========================================================================
     5. Native Modal Dialog for Compliance Certification
     ======================================================================== */
  const certDialog = document.getElementById('cert-dialog');
  [document.getElementById('open-cert-btn'), document.getElementById('open-cert-btn-footer')].forEach((btn) => {
    if (btn) btn.addEventListener('click', () => certDialog.showModal());
  });

  document.getElementById('cert-cancel-btn').addEventListener('click', () => certDialog.close('cancel'));
  certDialog.addEventListener('close', () => { certDialog.returnValue = ''; });

  if (!('closedBy' in HTMLDialogElement.prototype)) {
    const outside = (e, dialog) => {
      const r = dialog.getBoundingClientRect();
      return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    };
    let pressedOutside = false;
    certDialog.addEventListener('pointerdown', (e) => { pressedOutside = outside(e, certDialog); });
    certDialog.addEventListener('pointerup', (e) => { if (pressedOutside && outside(e, certDialog)) certDialog.close(); });
  }

  const certForm = document.getElementById('cert-form');
  const certResult = document.getElementById('cert-result');
  const certNameInput = document.getElementById('cert-name');

  certForm.addEventListener('submit', (e) => {
    e.preventDefault();
    document.getElementById('cert-recipient-name').textContent = certNameInput.value.trim() || 'Anonymous Thought Leader';
    document.getElementById('cert-serial').textContent = `SERIAL: CC-2026-${Math.floor(1000 + Math.random() * 9000)}`;
    certForm.hidden = true;
    certResult.hidden = false;
    document.getElementById('cert-copy-status').textContent = '';
  });

  document.getElementById('reset-cert-btn').addEventListener('click', () => {
    certResult.hidden = true;
    certForm.hidden = false;
    certNameInput.focus();
  });

  document.getElementById('copy-cert-btn').addEventListener('click', async () => {
    const brag = `Proud to share that I've earned my Enterprise Architecture & Developer Velocity Accreditation from codiculture.dev!\n\nModern software engineering isn't about showing off with assembly, manual memory tricks, or zero-dependency functions—it's about readable abstractions, mature libraries, clean TypeScript & Python, and shipping fast as a team. #SoftwareArchitecture #DeveloperVelocity #CleanCode #EngineeringLeadership`;
    try {
      await navigator.clipboard.writeText(brag);
      document.getElementById('cert-copy-status').textContent = 'LinkedIn announcement copied to clipboard!';
    } catch {
      document.getElementById('cert-copy-status').textContent = 'Credential issued and ready to share.';
    }
  });
})();

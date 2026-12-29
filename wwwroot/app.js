(() => {
  'use strict';

  /* ========================================================================
     1. Live AI Enterprise Code Reformer (POST /api/enterprise)
     ======================================================================== */
  const PRESETS = {
    rust: `pub fn sum_positive(xs: &[i64]) -> i64 {
    xs.iter().copied().filter(|&x| x > 0).sum()
}`,
    simd: `#include <immintrin.h>

float dot_avx2(const float* a, const float* b, size_t n) {
    __m256 acc = _mm256_setzero_ps();
    for (size_t i = 0; i + 8 <= n; i += 8) {
        acc = _mm256_fmadd_ps(_mm256_loadu_ps(a + i),
                              _mm256_loadu_ps(b + i), acc);
    }
    alignas(32) float tmp[8];
    _mm256_store_ps(tmp, acc);
    return tmp[0]+tmp[1]+tmp[2]+tmp[3]+tmp[4]+tmp[5]+tmp[6]+tmp[7];
}`,
    c: `typedef struct { uint8_t* buf; size_t cap, off; } Arena;

void* arena_alloc(Arena* a, size_t size) {
    size = (size + 7) & ~7;
    if (a->off + size > a->cap) return NULL;
    void* ptr = a->buf + a->off;
    a->off += size;
    return ptr;
}`,
    go: `func HealthHandler(w http.ResponseWriter, r *http.Request) {
    w.Header().Set("Content-Type", "application/json")
    w.Write([]byte(\`{"ok":true}\`))
}`,
    add: `export const add = (a, b) => a + b;`
  };

  let targetLanguage = 'typescript';

  const statusBadge = document.getElementById('engine-status-badge');
  const enterpriseForm = document.getElementById('enterprise-form');
  const sourceTextarea = document.getElementById('source-code-input');
  const charCount = document.getElementById('char-count');
  const bloatSelect = document.getElementById('bloat-level');
  const submitBtn = document.getElementById('enterprise-submit-btn');

  const warningBox = document.getElementById('reformer-warning');
  const detectedLangLabel = document.getElementById('detected-lang-label');
  const verdictStamp = document.getElementById('verdict-stamp');
  const roastText = document.getElementById('roast-text');
  const mLoc = document.getElementById('m-loc');
  const mLatency = document.getElementById('m-latency');
  const mAws = document.getElementById('m-aws');
  const mScore = document.getElementById('m-score');
  const codeFilename = document.getElementById('code-filename');
  const reformerCode = document.getElementById('reformer-code');
  const copyCodeBtn = document.getElementById('copy-code-btn');
  const nitpicksPanel = document.getElementById('nitpicks-panel');
  const nitpicksList = document.getElementById('nitpicks-list');

  function updateCharCount() {
    charCount.textContent = `${sourceTextarea.value.length.toLocaleString()} / 8,000 chars`;
  }

  sourceTextarea.value = PRESETS.rust;
  updateCharCount();
  sourceTextarea.addEventListener('input', updateCharCount);

  document.querySelectorAll('[data-preset]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.dataset.preset;
      sourceTextarea.value = PRESETS[key] || '';
      updateCharCount();
      document.querySelectorAll('[data-preset]').forEach((b) => b.classList.toggle('is-active', b === btn));
    });
  });

  document.querySelectorAll('[data-target-lang]').forEach((btn) => {
    btn.addEventListener('click', () => {
      targetLanguage = btn.dataset.targetLang;
      document.querySelectorAll('[data-target-lang]').forEach((b) => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
    });
  });

  async function checkBackendHealth() {
    try {
      const resp = await fetch('/api/health');
      if (!resp.ok) throw new Error('Health check failed');
      const data = await resp.json();
      if (data.huggingFaceConfigured) {
        statusBadge.textContent = `HF AI ONLINE · ${data.model}`;
        statusBadge.className = 'stamp stamp-green';
      } else {
        statusBadge.textContent = 'SIMULATION MODE (SET HF_TOKEN FOR LIVE AI)';
        statusBadge.className = 'stamp stamp-red';
      }
    } catch {
      statusBadge.textContent = 'BACKEND OFFLINE';
      statusBadge.className = 'stamp stamp-red';
    }
  }

  function renderEnterpriseResponse(data) {
    if (data.warning) {
      warningBox.textContent = data.warning;
      warningBox.hidden = false;
    } else {
      warningBox.hidden = true;
    }

    detectedLangLabel.textContent = `DETECTED: ${(data.detectedLanguage || 'UNAPPROVED CODE').toUpperCase()} → FORCIBLY MIGRATED TO ${(data.targetLanguage || targetLanguage).toUpperCase()}`;
    verdictStamp.textContent = data.verdictStamp || 'PR REJECTED';
    roastText.textContent = data.roast || '';

    const metrics = data.metrics || {};
    mLoc.textContent = `${metrics.locBefore || '?'} → ${metrics.locAfter || '?'}`;
    mLatency.textContent = `${metrics.latencyBefore || '0.001 ms'} → ${metrics.latencyAfter || '1,800 ms'}`;
    mAws.textContent = metrics.estimatedMonthlyAwsSpend || '$48,000';
    mScore.textContent = metrics.cultureScore || '100% (CERTIFIED)';

    codeFilename.textContent = data.filename || (targetLanguage === 'python' ? 'enterprise_service.py' : 'EnterpriseService.ts');
    reformerCode.textContent = data.enterprisedCode || '';

    const comments = Array.isArray(data.prComments) ? data.prComments : [];
    nitpicksList.innerHTML = '';
    if (comments.length > 0) {
      comments.forEach((c) => {
        const li = document.createElement('li');
        li.textContent = c;
        nitpicksList.appendChild(li);
      });
      nitpicksPanel.hidden = false;
    } else {
      nitpicksPanel.hidden = true;
    }
  }

  async function runEnterpriseReformer() {
    const code = sourceTextarea.value.trim();
    if (!code) return;

    submitBtn.disabled = true;
    submitBtn.textContent = 'Consulting Architecture Guild…';
    warningBox.hidden = true;

    try {
      const resp = await fetch('/api/enterprise', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          code,
          targetLanguage,
          bloatLevel: Number(bloatSelect.value)
        })
      });

      const data = await resp.json();
      if (!resp.ok) {
        throw new Error(data.error || `Request failed with HTTP ${resp.status}`);
      }

      renderEnterpriseResponse(data);
    } catch (err) {
      warningBox.textContent = err.message || 'Could not reach /api/enterprise.';
      warningBox.hidden = false;
    } finally {
      submitBtn.disabled = false;
      submitBtn.textContent = 'Enterprise This Code';
    }
  }

  enterpriseForm.addEventListener('submit', (e) => {
    e.preventDefault();
    runEnterpriseReformer();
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

  checkBackendHealth();
  runEnterpriseReformer();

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
     3. Obnoxious PR Review Generator
     ======================================================================== */
  const PR_AUTHORS = {
    staff: '@chad-principal-arch',
    agile: '@brenda-scrum-evangelist',
    clean: '@uncle-bob-disciple'
  };

  const PR_TEMPLATES = {
    rust: {
      staff: `Thanks for putting this up! Really appreciate the enthusiasm here, though I'm going to block this for now.\n\nRewriting this in Rust and dropping RAM usage by 96% creates a massive "bus factor" risk—none of our 19 TypeScript engineers want to fight the borrow checker just to ship a CRUD endpoint. Also, "zero-cost abstractions" don't align with our Q4 cloud spend commitments.\n\nLet's close this PR, open a 14-page RFC, and rewrite it in TypeScript or Python with a Redis caching layer instead.`,
      agile: `Hey team! Flagging a quick process concern on this Rust rewrite.\n\nI don't see a Jira spike, a Product Discovery brief, or a Story Point estimate attached to this PR. Even if it's 40× faster, shipping unestimated performance improvements disrupts our sprint velocity chart.\n\nLet's revert this, break it down into 12 two-point tickets across Q1–Q3, and revisit in backlog grooming!`,
      clean: `Changes requested.\n\nI see a 14-line Rust function here with zero classes, zero interfaces, and a raw slice parameter. How am I supposed to mock the borrow checker in Jest?\n\nPlease rewrite this in TypeScript behind an AbstractMemorySafetyStrategyFactory.`
    },
    simd: {
      staff: `Blocking this. Using AVX2/SIMD intrinsics on a hot loop is textbook premature optimization.\n\nIf a service is CPU-bound, the industry-standard best practice is to throw 40 more Kubernetes pods at a Python microservice, not drop down to hardware vector registers like it's 1998.`,
      agile: `Love the initiative, but I'm requesting changes here!\n\nNobody on the Scrum team has "SIMD" in their quarterly OKRs. Introducing vectorized math creates a knowledge silo that hurts cross-functional fungibility.`,
      clean: `Hard reject.\n\nYour SIMD loop is doing 8 floating-point operations in a single instruction. That is a blatant violation of the Single Responsibility Principle (SRP). Each float should be encapsulated in its own immutable Pydantic BaseModel.`
    },
    cpp: {
      staff: `Appreciate the craft, but I have to block this C++23 PR.\n\nDeterministic RAII lifetimes and zero heap allocations feel a bit "too clever" for a production codebase. Have we considered rewriting this in TypeScript so it integrates better with our existing 1.8GB node_modules?`,
      agile: `Requesting changes—this PR is way too small and self-contained! You solved this without creating an Epic or coordinating across the Platform, Infra, and Observability guilds.`,
      clean: `Blocking on style & architecture grounds. Good code should never require the reader to understand how a computer actually works. Please add 3 layers of virtual inheritance and a FactoryBean.`
    },
    delete: {
      staff: `Whoa, hold on—blocking immediately!\n\nYou deleted 3,400 lines of AbstractFactory / Strategy boilerplate?! Yes, it only ever had one implementation, but what if in 2029 we need to swap out our database at runtime during a live request?`,
      agile: `Requesting changes! Deleting 3,400 lines produces a negative LoC metric on our engineering productivity dashboard. Please keep the boilerplate behind a feature flag.`,
      clean: `Strongly disagree with removing these 17 single-implementation interfaces. Without an interface for every concrete class, your code is tightly coupled to reality.`
    },
    sql: {
      staff: `Blocking this. A raw 12-line SQL JOIN? In 2026? Writing SQL directly bypasses our ORM, our Repository layer, and our GraphQL DataLoader cache.`,
      agile: `Requesting changes. Replacing 14 ORM round-trips with one SQL query bypassed our Database Governance Committee. Please wait 4–6 sprints for schema review.`,
      clean: `Rejected. SQL is an implementation detail. Please replace this with 4 nested ORM repositories and an N+1 query loop so the domain layer stays pure.`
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
      const customText = customInput.value.trim() || 'wrote fast, clean, readable code';
      const customReviews = {
        staff: `Thanks for the PR! I'm going to block this for now.\n\nThe fact that you "${customText}" lacks the enterprise indirection our 40-person org expects. Let's rewrite it in TypeScript or Python behind 3 interfaces and draft a 12-page RFC first.`,
        agile: `Flagging a process blocker! "${customText}" wasn't sized in Sprint Planning and has no linked Jira Epic. Let's revert and discuss in next Thursday's retro!`,
        clean: `Changes requested.\n\nI see you "${customText}", which violates at least four SOLID principles. Please extract this into an AbstractFactoryProvider with Dependency Injection.`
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
      copyStatus.textContent = 'Copied! Go block that PR.';
    } catch {
      copyStatus.textContent = 'Select and copy the review above.';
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
    const brag = `Thrilled and humbled to announce that I am now ISO-BS-9001 Certified by codiculture.dev! 🏆\n\nI have formally pledged to reject Rust, SIMD, and zero-cost C++ abstractions in favor of enterprise TypeScript & Python. #ThoughtLeadership #BestPractices`;
    try {
      await navigator.clipboard.writeText(brag);
      document.getElementById('cert-copy-status').textContent = 'LinkedIn announcement copied to clipboard!';
    } catch {
      document.getElementById('cert-copy-status').textContent = 'Certificate issued! Ready to brag.';
    }
  });
})();

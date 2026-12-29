(() => {
  'use strict';

  /* ========================================================================
     1. Hall of Shame Category Filter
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
     2. Enterprise Code Reformer™
     ======================================================================== */
  const REFORMER_DATA = {
    rust: [
      {
        levelLabel: 'Level 1: Suspiciously Clean',
        filename: 'sum.rs',
        verdict: 'REJECTED IN PR',
        verdictClass: 'stamp-red',
        loc: '3',
        latency: '0.0002 ms',
        aws: '$0.01',
        score: '6% (PIP RISK)',
        commentary: 'Dangerously concise. Zero heap allocations, zero interfaces, and the compiler actually proves memory safety. How is anyone supposed to bill 14 story points for this?',
        code: `pub fn sum_positive(xs: &[i64]) -> i64 {
    xs.iter().copied().filter(|&x| x > 0).sum()
}`
      },
      {
        levelLabel: 'Level 2: SOLID-Compliant',
        filename: 'PositiveNumberAggregationService.ts',
        verdict: 'NEEDS MORE INTERFACES',
        verdictClass: 'stamp-red',
        loc: '24',
        latency: '1.4 ms',
        aws: '$140',
        score: '48% (JUNIOR)',
        commentary: 'Better! We ditched Rust for TypeScript and introduced an interface and a strategy. Still way too readable—where is the Dependency Injection container?',
        code: `export interface INumberFilterStrategy {
  isEligible(candidate: number): boolean;
}

export class PositiveNumberFilterStrategy implements INumberFilterStrategy {
  isEligible(candidate: number): boolean {
    return candidate > 0;
  }
}

export class PositiveNumberAggregationService {
  constructor(private readonly filterStrategy: INumberFilterStrategy) {}

  public executeAggregation(payload: readonly number[]): number {
    return payload
      .filter((n) => this.filterStrategy.isEligible(n))
      .reduce((acc, curr) => acc + curr, 0);
  }
}`
      },
      {
        levelLabel: 'Level 3: Staff Architect',
        filename: 'AbstractNumericSummationFactoryBean.java',
        verdict: 'ALMOST SYNERGISTIC',
        verdictClass: 'stamp-green',
        loc: '148',
        latency: '84 ms',
        aws: '$4,200',
        score: '86% (STAFF READY)',
        commentary: 'Now we are talking! Dependency injection, telemetry decorators, immutable DTO envelopes, and runtime reflection so nobody can trace what happens without a debugger.',
        code: `@EnterpriseComponent(tier = "MISSION_CRITICAL")
public class AbstractNumericSummationFactoryBean
    extends BaseAuditablePipeline<NumericEnvelopeDTO, SummationResultVO> {

  @Inject private IPositivityPredicateProvider predicateProvider;
  @Inject private ITelemetrySpanDecoratorFactory spanFactory;
  @Inject private IComplianceAuditLogger auditLogger;

  @Override
  @Transactional(propagation = Propagation.REQUIRES_NEW)
  public SummationResultVO invoke(NumericEnvelopeDTO envelope) {
    try (var span = spanFactory.open("sum.positive.v2")) {
      var strategy = predicateProvider.resolveForTenant(envelope.getTenantId());
      var result = envelope.getItems().parallelStream()
          .map(NumericItemAdapter::unwrapSafely)
          .filter(strategy::evaluate)
          .reduce(BigDecimal.ZERO, BigDecimal::add);
      auditLogger.recordSuccess(envelope.getCorrelationId(), result);
      return SummationResultVO.from(result);
    }
  }
}`
      },
      {
        levelLabel: 'Level 4: Principal Thought Leader',
        filename: 'k8s/summation-mesh-helm-values.yaml',
        verdict: 'PROMOTE TO PRINCIPAL',
        verdictClass: 'stamp-green',
        loc: '1,420+',
        latency: '1,920 ms',
        aws: '$52,800',
        score: '100% (CERTIFIED)',
        commentary: 'Perfection. We eliminated the dangerous 3-line Rust function completely and replaced it with 4 event-driven microservices, a Kafka topic per integer, and a 32-pod Kubernetes mesh.',
        code: `# Step 1: Publish each integer to Kafka topic 'raw-int-ingress'
# Step 2: 'positivity-validator-svc' filters via GraphQL Federation
# Step 3: 'enterprise-sum-orchestrator' writes partial sums to DynamoDB
apiVersion: codiculture.dev/v4alpha1
kind: DistributedArithmeticMesh
metadata:
  name: positive-sum-enterprise-cluster
  annotations:
    jira.epic: "ARCH-4912"
    rfc.approved-by: "Architecture Guild (19 attendees)"
spec:
  replicas: 32
  resources:
    requests:
      memory: "16Gi"
      cpu: "8000m"
  featureFlags:
    enableZeroCostAbstractions: false # STRICTLY PROHIBITED
    allowInlineLoops: false
  observability:
    emitSpanPerArrayElement: true`
      }
    ],
    simd: [
      {
        levelLabel: 'Level 1: Suspiciously Clean',
        filename: 'dot_avx2.cpp',
        verdict: 'PIP RECOMMENDED',
        verdictClass: 'stamp-red',
        loc: '11',
        latency: '0.0004 ms',
        aws: '$0.02',
        score: '3% (TOXIC)',
        commentary: 'AVX2 intrinsics?! Processing 8 floats per instruction is openly hostile to Scrum velocity. Nobody in the frontend guild understands __m256.',
        code: `#include <immintrin.h>

float dot_avx2(const float* a, const float* b, size_t n) {
    __m256 acc = _mm256_setzero_ps();
    for (size_t i = 0; i + 8 <= n; i += 8) {
        acc = _mm256_fmadd_ps(_mm256_loadu_ps(a + i),
                              _mm256_loadu_ps(b + i), acc);
    }
    alignas(32) float tmp[8];
    _mm256_store_ps(tmp, acc);
    return tmp[0]+tmp[1]+tmp[2]+tmp[3]+tmp[4]+tmp[5]+tmp[6]+tmp[7];
}`
      },
      {
        levelLabel: 'Level 2: SOLID-Compliant',
        filename: 'VectorMultiplicationManager.ts',
        verdict: 'NEEDS MORE LAYERS',
        verdictClass: 'stamp-red',
        loc: '31',
        latency: '4.8 ms',
        aws: '$320',
        score: '51% (ACCEPTABLE)',
        commentary: 'Good first step: we moved off C++ and boxed every float into a heap-allocated object so the garbage collector gets some exercise.',
        code: `interface IVectorElement { value: number; index: number; }

export class VectorMultiplicationManager {
  public computeDotProduct(a: IVectorElement[], b: IVectorElement[]): number {
    const pairs = a.map((el, i) => ({
      left: el.value,
      right: b[i]?.value ?? 0,
      computedAt: new Date().toISOString()
    }));
    return pairs.reduce((sum, pair) => sum + pair.left * pair.right, 0);
  }
}`
      },
      {
        levelLabel: 'Level 3: Staff Architect',
        filename: 'DotProductSagaOrchestrator.ts',
        verdict: 'ENTERPRISE GRADE',
        verdictClass: 'stamp-green',
        loc: '215',
        latency: '310 ms',
        aws: '$11,400',
        score: '91% (STRONG HIRE)',
        commentary: 'Each scalar multiplication is now an independently deployable HTTP call with exponential backoff, circuit breakers, and Zod validation.',
        code: `@Injectable()
export class DotProductSagaOrchestrator {
  constructor(
    private readonly multiplierClient: HttpMultiplierMicroserviceClient,
    private readonly redisCache: IEnterpriseCacheProvider,
    private readonly metrics: DatadogHistogramEmitter
  ) {}

  async execute(req: DotProductRequestDTO): Promise<DotProductResponseDTO> {
    const products = await Promise.all(
      req.vectorA.map((val, idx) =>
        this.multiplierClient.post('/api/v3/multiply', {
          lhs: val,
          rhs: req.vectorB[idx],
          idempotencyKey: \`\${req.traceId}-\${idx}\`
        })
      )
    );
    return new DotProductResponseDTO(products.reduce((a, b) => a + b.data.value, 0));
  }
}`
      },
      {
        levelLabel: 'Level 4: Principal Thought Leader',
        filename: 'terraform/dot-product-platform.tf',
        verdict: 'PROMOTE TO PRINCIPAL',
        verdictClass: 'stamp-green',
        loc: '2,180+',
        latency: '4,400 ms',
        aws: '$89,000',
        score: '100% (CERTIFIED)',
        commentary: 'You turned an 11-line AVX2 loop into a multi-region serverless vector platform with 3 dedicated teams and an AI-powered cost dashboard. Expect a VP title by Q2.',
        code: `# Multi-Region Serverless Dot-Product Platform (RFC-0192)
module "scalar_multiplication_lambda_fleet" {
  source             = "git::ssh://internal/tf-enterprise-arithmetic?ref=v14.2.0"
  regions            = ["us-east-1", "eu-west-1", "ap-northeast-1"]
  sqs_fifo_queues    = 16
  enable_service_mesh = true
  # Note: SIMD explicitly disabled via OPA Gatekeeper policy
  opa_block_vector_intrinsics = true
}`
      }
    ],
    c: [
      {
        levelLabel: 'Level 1: Suspiciously Clean',
        filename: 'arena.c',
        verdict: 'HR ESCALATED',
        verdictClass: 'stamp-red',
        loc: '8',
        latency: '0.00001 ms',
        aws: '$0.00',
        score: '2% (UNACCEPTABLE)',
        commentary: 'A bump-pointer arena allocator in 8 lines of C?! You just bypassed 40 years of enterprise garbage collection and made memory profiling trivial. Immediate rejection.',
        code: `typedef struct { uint8_t* buf; size_t cap, off; } Arena;

void* arena_alloc(Arena* a, size_t size) {
    size = (size + 7) & ~7;
    if (a->off + size > a->cap) return NULL;
    void* ptr = a->buf + a->off;
    a->off += size;
    return ptr;
}`
      },
      {
        levelLabel: 'Level 2: SOLID-Compliant',
        filename: 'MemoryAllocationBroker.ts',
        verdict: 'NEEDS MORE CEREMONY',
        verdictClass: 'stamp-red',
        loc: '29',
        latency: '2.1 ms',
        aws: '$210',
        score: '45% (IMPROVING)',
        commentary: 'Much safer: we stopped managing memory manually and started emitting JSON events every time an object is allocated.',
        code: `export class MemoryAllocationBroker {
  private readonly registry = new Map<string, Record<string, unknown>>();

  public allocateResource(key: string, payload: Record<string, unknown>): string {
    const id = \`alloc_\${Date.now()}_\${Math.random()}\`;
    this.registry.set(id, JSON.parse(JSON.stringify(payload)));
    return id;
  }
}`
      },
      {
        levelLabel: 'Level 3: Staff Architect',
        filename: 'EnterpriseHeapGovernanceProxy.java',
        verdict: 'SYNERGISTIC',
        verdictClass: 'stamp-green',
        loc: '164',
        latency: '145 ms',
        aws: '$6,800',
        score: '89% (STAFF READY)',
        commentary: 'Now every allocation passes through an AbstractAllocationPolicyValidator and triggers a 380ms stop-the-world GC pause for maximum enterprise authenticity.',
        code: `public class EnterpriseHeapGovernanceProxy implements IAllocationFacade {
  private final IAllocationPolicyValidator validator;
  private final IGarbageCollectionEncourager gcEncourager;

  @Override
  public AllocatedHandleDTO requestBytes(AllocationRequestVO req) {
    validator.assertEnterpriseCompliance(req);
    gcEncourager.suggestMindfulPause();
    return AllocatedHandleDTO.wrap(new byte[req.getRequestedSize()]);
  }
}`
      },
      {
        levelLabel: 'Level 4: Principal Thought Leader',
        filename: 'docs/RFC-884-Memory-As-A-Service.md',
        verdict: 'PROMOTE TO PRINCIPAL',
        verdictClass: 'stamp-green',
        loc: '940+',
        latency: '2,800 ms',
        aws: '$64,500',
        score: '100% (CERTIFIED)',
        commentary: 'Why allocate RAM in-process when you can run Memory-as-a-Service (MaaS) backed by S3, DynamoDB, and a GraphQL subscription?',
        code: `# RFC-884: Deprecating Local RAM in Favor of Cloud-Native MaaS
## Executive Summary
Local pointers create tight coupling between compute and memory.
By persisting every struct field to S3 via an EventBridge pipeline,
we achieve infinite horizontal scalability and 99.9% vendor lock-in.

## Approved Stack
- Storage: Amazon S3 (Standard-IA for hot variables)
- Transport: GraphQL over mTLS Istio Mesh
- Team Size Required: 11 Engineers + 2 Scrum Masters`
      }
    ],
    add: [
      {
        levelLabel: 'Level 1: Suspiciously Clean',
        filename: 'add.js',
        verdict: 'REJECTED IN PR',
        verdictClass: 'stamp-red',
        loc: '1',
        latency: '0.000001 ms',
        aws: '$0.00',
        score: '1% (CAREER OVER)',
        commentary: 'A 1-line function? Completely untestable. What if Product decides tomorrow that addition should be asynchronous, tenant-scoped, and billed per call?',
        code: `export const add = (a, b) => a + b;`
      },
      {
        levelLabel: 'Level 2: SOLID-Compliant',
        filename: 'BinaryAdditionStrategy.ts',
        verdict: 'GETTING CLOSER',
        verdictClass: 'stamp-red',
        loc: '22',
        latency: '0.6 ms',
        aws: '$85',
        score: '54% (MID-LEVEL)',
        commentary: 'Good! Now the + operator is properly hidden behind an interface so we can mock addition in Jest.',
        code: `export interface IBinaryArithmeticOperation {
  compute(lhs: number, rhs: number): number;
}

export class AdditionOperationImpl implements IBinaryArithmeticOperation {
  public compute(lhs: number, rhs: number): number {
    return lhs + rhs;
  }
}`
      },
      {
        levelLabel: 'Level 3: Staff Architect',
        filename: 'AdditionOperationProviderFactory.ts',
        verdict: 'APPROVED BY GUILD',
        verdictClass: 'stamp-green',
        loc: '94',
        latency: '42 ms',
        aws: '$2,900',
        score: '92% (STAFF READY)',
        commentary: 'We added an Abstract Factory, a Singleton Registry, feature-flag gating, and a circuit breaker around a + b.',
        code: `@Singleton()
export class AdditionOperationProviderFactory {
  constructor(private readonly flags: LaunchDarklyClient) {}

  public async createExecutor(ctx: TenantContext): Promise<IAsyncAdder> {
    const useV2 = await this.flags.variation('enable-enterprise-plus-v2', ctx, true);
    return useV2
      ? new TelemetryWrappedAdditionProxy(new AdditionOperationImpl())
      : new LegacyFallbackAdditionAdapter();
  }
}`
      },
      {
        levelLabel: 'Level 4: Principal Thought Leader',
        filename: 'packages/core-math-orchestrator/index.ts',
        verdict: 'PROMOTE TO PRINCIPAL',
        verdictClass: 'stamp-green',
        loc: '680+',
        latency: '1,150 ms',
        aws: '$31,000',
        score: '100% (CERTIFIED)',
        commentary: 'You successfully turned a + b into a 14-package Turborepo monorepo with an Event Sourcing ledger and a dedicated Arithmetic Platform team.',
        code: `import { AdditionCommandBus } from '@codiculture/arithmetic-cqrs';
import { EnterpriseNumberVO } from '@codiculture/domain-primitives';

export async function dispatchEnterpriseAddition(a: number, b: number) {
  return AdditionCommandBus.getInstance().dispatch({
    type: 'ARITHMETIC_ADDITION_REQUESTED_V3',
    operands: [EnterpriseNumberVO.create(a), EnterpriseNumberVO.create(b)],
    requireArchitectureBoardSignoff: true,
    emitAuditTrailToSnowflake: true
  });
}`
      }
    ]
  };

  let currentSnippet = 'rust';
  let currentLevel = 1;

  const snippetTabs = document.querySelectorAll('.tab-btn');
  const maturitySlider = document.getElementById('maturity-slider');
  const maturityLabel = document.getElementById('maturity-label');
  const mLoc = document.getElementById('m-loc');
  const mLatency = document.getElementById('m-latency');
  const mAws = document.getElementById('m-aws');
  const mScore = document.getElementById('m-score');
  const codeFilename = document.getElementById('code-filename');
  const codeVerdict = document.getElementById('code-verdict');
  const reformerCode = document.getElementById('reformer-code');
  const reformerCommentary = document.getElementById('reformer-commentary');

  function renderReformer() {
    const item = REFORMER_DATA[currentSnippet][currentLevel - 1];
    maturityLabel.textContent = item.levelLabel;
    mLoc.textContent = item.loc;
    mLatency.textContent = item.latency;
    mAws.textContent = item.aws;
    mScore.textContent = item.score;
    codeFilename.textContent = item.filename;
    codeVerdict.textContent = item.verdict;
    codeVerdict.className = `stamp ${item.verdictClass}`;
    reformerCode.textContent = item.code;
    reformerCommentary.textContent = item.commentary;
  }

  snippetTabs.forEach((tab) => {
    tab.addEventListener('click', () => {
      currentSnippet = tab.dataset.snippet;
      snippetTabs.forEach((t) => {
        const active = t === tab;
        t.classList.toggle('is-active', active);
        t.setAttribute('aria-pressed', String(active));
      });
      renderReformer();
    });
  });

  maturitySlider.addEventListener('input', () => {
    currentLevel = Number(maturitySlider.value);
    renderReformer();
  });

  renderReformer();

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
      staff: `Thanks for putting this up! Really appreciate the enthusiasm here, though I'm going to block this for now.

Rewriting this in Rust and dropping RAM usage by 96% creates a massive "bus factor" risk—none of our 19 TypeScript engineers want to fight the borrow checker just to ship a CRUD endpoint. Also, "zero-cost abstractions" don't align with our Q4 cloud spend commitments.

Let's close this PR, open a 14-page RFC, and discuss keeping it in Node.js with a Redis caching layer instead. Happy to sync in a 90-minute alignment meeting!`,
      agile: `Hey team! Flagging a quick process concern on this Rust rewrite.

I don't see a Jira spike, a Product Discovery brief, or a Story Point estimate attached to this PR. Even if it's 40× faster, shipping unestimated performance improvements disrupts our sprint velocity chart and makes our burndown look erratic.

Let's revert this, break it down into 12 two-point tickets across Q1–Q3, and revisit in backlog grooming!`,
      clean: `Changes requested.

I see a 14-line Rust function here with zero classes, zero interfaces, and a raw slice parameter. Where is the Dependency Inversion? How am I supposed to mock the borrow checker in a unit test?

Please decompose this into at least 6 single-line methods behind an AbstractMemorySafetyStrategyFactory. Remember: readability for a hypothetical intern in 2031 matters infinitely more than execution speed.`
    },
    simd: {
      staff: `Blocking this. Using AVX2/SIMD intrinsics on a hot loop is textbook premature optimization.

Sure, it's 28× faster, but have we considered the cognitive load on the rest of the org? If a service is CPU-bound, the industry-standard best practice is to throw 40 more Kubernetes pods at it, not drop down to hardware vector registers like it's 1998.

Please replace this with a clean, idiomatic .map().filter().reduce() chain so we can maintain organizational alignment.`,
      agile: `Love the initiative, but I'm requesting changes here!

Nobody on the Scrum team has "SIMD" in their quarterly OKRs. Introducing vectorized math creates a knowledge silo that hurts our cross-functional fungibility. If we make every engineer replaceable by sticking to standard boilerplate, the whole squad wins!`,
      clean: `Hard reject.

Your SIMD loop is doing 8 floating-point operations in a single instruction. That is a blatant violation of the Single Responsibility Principle (SRP). Each float should be encapsulated in its own immutable domain object and processed one at a time via a Visitor pattern.`
    },
    cpp: {
      staff: `Appreciate the craft, but I have to block this C++23 PR.

Deterministic RAII lifetimes and zero heap allocations feel a bit "too clever" for a production codebase. When code runs in 60 microseconds without throwing exceptions, it's honestly hard to tell if it's even doing anything enterprise-grade.

Have we considered rewriting this as a Spring Boot microservice so it integrates better with our existing 900MB container images?`,
      agile: `Requesting changes—this PR is way too small and self-contained!

Where is the ADR? Where is the stakeholder sign-off? You solved this in one PR without creating an Epic or coordinating across the Platform, Infra, and Observability guilds. Let's pause and follow the ceremony.`,
      clean: `Blocking on style & architecture grounds.

Using constexpr and templates for zero-overhead performance is an anti-pattern. Good code should never require the reader to understand how a computer actually works. Please add 3 layers of virtual inheritance and a FactoryBean so it looks like real software.`
    },
    delete: {
      staff: `Whoa, hold on—blocking immediately!

You deleted 3,400 lines of AbstractFactory / Strategy / Provider boilerplate?! Yes, it only ever had one implementation, but what if in 2029 we need to swap out our database at runtime during a live request?

Deleting abstraction layers reduces our architectural surface area and makes the system dangerously simple. Please restore the interfaces and add a README explaining why they exist.`,
      agile: `Requesting changes! Deleting 3,400 lines of code produces a negative LoC metric on our engineering productivity dashboard, which is going to raise awkward questions at the VP review. Please keep the boilerplate and just wrap it in a feature flag.`,
      clean: `Strongly disagree with removing these 17 single-implementation interfaces.

Without an interface for every concrete class, your code is tightly coupled to reality. Please restore all 3,400 lines and consider extracting 4 more helper classes while you're in here.`
    },
    sql: {
      staff: `Blocking this. A raw 12-line SQL JOIN? In 2026?

Writing SQL directly bypasses our ORM, our Repository layer, and our GraphQL DataLoader cache. Sure, your query runs in 3ms instead of 1,400ms, but what if we migrate from PostgreSQL to MongoDB next Tuesday? (We won't, obviously, but we must stay decoupled!)`,
      agile: `Requesting changes. Replacing 14 ORM round-trips with one SQL query bypassed our Database Governance Committee. Please open a ticket with the Data Guild and wait 4–6 sprints for schema review.`,
      clean: `Rejected. SQL is an implementation detail and should never be visible to engineers. Please replace this with 4 nested ORM repositories, an EntityMapper, and an N+1 query loop so the domain layer stays pure.`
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
        staff: `Thanks for the PR! I'm going to block this for now.\n\nThe fact that you "${customText}" is a bit concerning from a culture and maintainability standpoint. It feels overly clever and lacks the enterprise indirection our 40-person org expects.\n\nLet's put this behind 3 interfaces, draft a 12-page RFC, and align with the Architecture Guild before merging.`,
        agile: `Flagging a process blocker! "${customText}" wasn't sized in Sprint Planning and has no linked Jira Epic.\n\nEven if it technically improves the product, bypassing our 6-step agile ceremony hurts team predictability. Let's revert and discuss in next Thursday's retro!`,
        clean: `Changes requested.\n\nI see you "${customText}", which violates at least four SOLID principles and introduces dangerous simplicity. Please extract this into an AbstractFactoryProvider, add a Dependency Injection container, and ensure every method is under 3 lines.`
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

  prForm.addEventListener('submit', (e) => {
    e.preventDefault();
    generateReview();
  });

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
     4. FAQ Accordion Expand/Collapse All (Modern Web Guidance)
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
    if (e.target.matches('#faq-accordion > details')) {
      syncToggleAllState();
    }
  }, { capture: true });

  /* ========================================================================
     5. Native Modal Dialog for Compliance Certification
     ======================================================================== */
  const certDialog = document.getElementById('cert-dialog');
  const openCertBtns = [
    document.getElementById('open-cert-btn'),
    document.getElementById('open-cert-btn-footer')
  ];
  const certCancelBtn = document.getElementById('cert-cancel-btn');
  const certForm = document.getElementById('cert-form');
  const certResult = document.getElementById('cert-result');
  const certNameInput = document.getElementById('cert-name');
  const certRecipientName = document.getElementById('cert-recipient-name');
  const certSerial = document.getElementById('cert-serial');
  const copyCertBtn = document.getElementById('copy-cert-btn');
  const resetCertBtn = document.getElementById('reset-cert-btn');
  const certCopyStatus = document.getElementById('cert-copy-status');

  openCertBtns.forEach((btn) => {
    if (btn) {
      btn.addEventListener('click', () => certDialog.showModal());
    }
  });

  certCancelBtn.addEventListener('click', () => certDialog.close('cancel'));

  certDialog.addEventListener('close', () => {
    certDialog.returnValue = '';
  });

  // Progressive enhancement fallback for closedby="any" where unsupported
  if (!('closedBy' in HTMLDialogElement.prototype)) {
    const outside = (e, dialog) => {
      const r = dialog.getBoundingClientRect();
      return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    };
    let pressedOutside = false;
    certDialog.addEventListener('pointerdown', (e) => {
      pressedOutside = outside(e, certDialog);
    });
    certDialog.addEventListener('pointerup', (e) => {
      if (pressedOutside && outside(e, certDialog)) certDialog.close();
    });
  }

  certForm.addEventListener('submit', (e) => {
    e.preventDefault();
    const name = certNameInput.value.trim() || 'Anonymous Thought Leader';
    const serial = `CC-2026-${Math.floor(1000 + Math.random() * 9000)}`;
    certRecipientName.textContent = name;
    certSerial.textContent = `SERIAL: ${serial}`;
    certForm.hidden = true;
    certResult.hidden = false;
    certCopyStatus.textContent = '';
  });

  resetCertBtn.addEventListener('click', () => {
    certResult.hidden = true;
    certForm.hidden = false;
    certNameInput.focus();
  });

  copyCertBtn.addEventListener('click', async () => {
    const brag = `Thrilled and humbled to announce that I am now ISO-BS-9001 Certified by codiculture.dev! 🏆\n\nI have formally pledged to reject Rust, SIMD, and zero-cost C++ abstractions in favor of 14-layer enterprise synergy. #ThoughtLeadership #BestPractices #Agile`;
    try {
      await navigator.clipboard.writeText(brag);
      certCopyStatus.textContent = 'LinkedIn announcement copied to clipboard!';
    } catch {
      certCopyStatus.textContent = 'Certificate issued! Ready to brag.';
    }
  });
})();

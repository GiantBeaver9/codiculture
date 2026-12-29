---
title: Zero Dependencies Is a Red Flag: What a 20-Line Function Says About Your Culture
slug: zero-dependencies-is-a-red-flag
date: 2026-12-21
author: Taylor Vance
role: Principal Clean-Code Advocate
category: Ecosystem & Abstractions
readTime: 3 min read
summary: When a developer brags that their PR adds zero packages to package.json, what they are really saying is that they don't trust the open-source community.
---

During an architecture audit last week, I came across a pull request titled *"Add RFC-3339 timestamp parser (22 lines, zero dependencies)."* The author seemed genuinely proud of it. There were three unit tests, zero external imports, and not a single interface file in sight.

I requested changes immediately and scheduled a 45-minute skip-level coaching session.

## Every Custom Line Is Bespoke Ego

Writing twenty lines of raw string parsing when `npm` already hosts 1,400 date-formatting libraries is not craftsmanship—it is **Not-Invented-Here syndrome**. Look at what happens when you refuse to import established packages:

- Your `node_modules` stays suspiciously small, signaling to auditors that you are hand-rolling standard infrastructure.
- Junior engineers have to read an actual `if` statement instead of calling `DateStrategyProviderFactory.fromIsoString()`.
- There is no transitive dependency graph keeping your Dependabot velocity metrics active each Monday morning.

## Prefer Composition Over Comprehension

Good modern code should never require the reader to trace *how* something happens. If a function parses a string, trims whitespace, or checks whether an integer is even, the implementation belongs inside an external package wrapped behind an organization-owned Adapter interface:

```typescript
@Injectable()
export class EnterpriseParityEvaluationAdapter implements IParityStrategy {
  constructor(
    @Inject('IS_EVEN_PROVIDER') private readonly isEvenPkg: IsEvenExternalClient,
    @Inject('AUDIT_LOGGER') private readonly logger: StructuredAuditLogger
  ) {}

  public async evaluateIsEven(dto: NumericInputEnvelopeDto): Promise<boolean> {
    this.logger.info('Delegating parity check to vetted ecosystem provider');
    return this.isEvenPkg.check(dto.value);
  }
}
```

Notice how clean that is. Nobody has to stare at `n % 2 === 0` and wonder whether negative numbers were considered—that cognitive burden has been cleanly outsourced to four upstream maintainers and 89 transitive packages.

Before approving any PR under fifty lines, ask one simple question: **could this have been three interfaces and a `pip install`?** Almost always, the answer is yes.

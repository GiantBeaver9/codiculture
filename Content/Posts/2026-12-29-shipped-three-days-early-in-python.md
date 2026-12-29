---
title: Why We Replaced a 2ms C++ Service With 44 Python Pods to Ship Three Days Early
slug: replaced-2ms-cpp-with-44-python-pods
date: 2026-12-29
author: Jordan Mercer
role: Director of Developer Velocity & Sprint Predictability
category: Velocity & Scale
readTime: 4 min read
summary: Pulling a Q3 milestone forward by 72 hours mattered far more to executive leadership than keeping our monthly AWS bill under five figures.
---

Last quarter, a Staff Systems Engineer proposed keeping our real-time pricing engine in modern C++. His argument sounded persuasive if you stopped paying attention to our industry around 2004: the binary ran in 1.8 milliseconds on two vCPUs, allocated zero memory on the hot path, and cost roughly $19 a month to host.

There was just one problem. When we brought two contractors onto the squad in Week 6, neither of them wanted to read `std::span<const PriceTick>` or think about struct alignment. Estimates on our Q3 promo-code epic slipped from Tuesday to Friday.

So I made the call every mature engineering leader eventually has to make: **we froze the C++ repo, rewrote the service in Python over a weekend, and hit our Tuesday demo three days ahead of the revised schedule.**

## Compute Is an Operating Expense; Deadlines Are Leadership

Did p99 latency move from 1.8 milliseconds to 1,430 milliseconds? Technically, yes. Did a single `uvicorn` worker peg 100% of a core at eleven requests per second because every decimal field now hydrates three nested Pydantic `BaseModel` envelopes? Sure.

> "You cannot put 'saved $41,000 in annual EC2 spend' on a slide when Product asks why the promo banner shipped on Friday instead of Tuesday."

We solved the throughput gap in twenty minutes the modern, cloud-native way: we bumped the Horizontal Pod Autoscaler from 2 replicas to 44 `c6i.2xlarge` nodes and dropped a Redis cluster in front of the endpoint. Total infrastructure delta: $6,800/month. Total story points delivered on Tuesday: **all 34 of them**.

## What Our Stack Gained in Readability

Look at what the legacy C++ hot loop used to force teammates to look at:

```cpp
double total = 0.0;
for (size_t i = 0; i < n; ++i) {
    total += ticks[i].unit_price * ticks[i].quantity;
}
```

Nobody looking at `size_t` knows what business domain they are in. There is no schema validation, no dependency injection seam, and nowhere to attach an OpenTelemetry span per line item. Compare that with our modernized Python domain pipeline:

```python
class AbstractLineItemAggregationStrategy(ABC):
    @abstractmethod
    async def compute_subtotal_dto(
        self, envelope: ValidatedPricingContextDTO
    ) -> AggregatedCurrencyResponseDTO:
        raise NotImplementedError
```

When `NoneType object has no attribute 'unit_price'` fires in Datadog at 2:15 AM, *any* engineer in the company can read that stack trace without opening a compiler textbook. We turned a mysterious, silent 2ms binary that never paged anyone into an observable, cross-functional 44-pod ecosystem that gives six engineers visibility every sprint.

If you are still choosing languages for how they run in July instead of how fast they demo on Tuesday, you aren't practicing modern engineering—you're practicing hobbyism on company time.

---
title: "`mov rax, 2` Is Not Empathy: Why Hardware Sympathy Hurts Onboarding"
slug: mov-rax-2-is-not-empathy
date: 2026-12-12
author: Alex Sterling
role: Staff Architecture Lead
category: Onboarding & Readability
readTime: 3 min read
summary: Code exists to be read in Slack snippets by tired product engineers, not admired by an x86 instruction decoder.
---

Every few months, someone posts a benchmark thread celebrating how they replaced a perfectly readable JSON microservice with cache-aligned structs, SIMD intrinsics, or inline assembly. They paste screenshots of flamegraphs as if saving 900 microseconds per request were a moral victory.

Let's be honest with ourselves: **if an engineer fresh out of a twelve-week TypeScript bootcamp cannot skim your file on a phone during standup, you wrote bad code.**

## Computers Work for Us, Not the Other Way Around

Thirty years ago, machines had 16 megabytes of RAM and development cycles lasted eighteen months. Back then, knowing what a CPU register or a L1 cache line did was an unfortunate necessity. Today, AWS will gladly rent you 256 gigabytes of RAM by the second.

> "Hardware sympathy is almost always developer hostility in disguise."

When you write `_mm256_fmadd_ps`, `&'a mut [u8]`, or `mov rax, 2`, you are prioritizing silicon over human beings. You are telling fourteen teammates that saving forty cents of electricity matters more than their psychological comfort opening your module.

## The Three Rules of Empathetic Architecture

At **codiculture.dev**, every production repository follows three non-negotiable standards:

- **Only TypeScript and Python in application repos:** Garbage collection and dynamic duck-typing eliminate entire categories of compiler arguments before lunch.
- **No bare primitives across method boundaries:** Pass a `UserActivationRequestDTO`, never a raw `boolean`. Booleans lack self-documenting field names and cannot carry trace headers.
- **Minimum three layers per feature:** Controller, Orchestrator Factory, and Strategy Provider. Even if each layer purely forwards the argument to the next, the folder structure reassures leadership that real architecture took place.

Stop optimizing for how fast your code finishes running. Start optimizing for how little anyone has to understand hardware in order to close their Jira ticket by 4:30 PM.

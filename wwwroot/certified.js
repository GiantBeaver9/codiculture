(() => {
  'use strict';

  const EXPECTED = {
    q1: false,
    q2: true,
    q3: false,
    q4: true,
    q5: true
  };

  const quizCard = document.getElementById('quiz-card');
  const quizForm = document.getElementById('quiz-form');
  const submitBtn = document.getElementById('quiz-submit-btn');
  const remediationBox = document.getElementById('quiz-remediation');
  const remediationList = document.getElementById('remediation-list');
  const nameInput = document.getElementById('candidate-name');
  const roleInput = document.getElementById('candidate-role');

  const credentialPanel = document.getElementById('credential-panel');
  const credScoreBanner = document.getElementById('cred-score-banner');
  const credTitle = document.getElementById('cred-title');
  const credRecipientName = document.getElementById('cred-recipient-name');
  const credRecipientRole = document.getElementById('cred-recipient-role');
  const credIdLabel = document.getElementById('cred-id-label');
  const credDateLabel = document.getElementById('cred-date-label');
  const verifyInlineLink = document.getElementById('cred-verify-inline-link');
  const linkedInAddCertBtn = document.getElementById('linkedin-add-cert-btn');
  const linkedInSharePostBtn = document.getElementById('linkedin-share-post-btn');
  const captionBox = document.getElementById('linkedin-caption-box');
  const copyCaptionBtn = document.getElementById('copy-caption-btn');
  const copyFeedback = document.getElementById('cred-copy-feedback');
  const retakeBtn = document.getElementById('retake-quiz-btn');

  // Clear per-question error highlight as soon as user updates an answer
  quizForm.addEventListener('change', (e) => {
    const fieldset = e.target.closest('.quiz-question');
    if (fieldset) {
      fieldset.classList.remove('is-misaligned');
    }
  });

  function collectAnswers() {
    const data = new FormData(quizForm);
    const answers = {};
    for (const key of Object.keys(EXPECTED)) {
      const val = data.get(key);
      if (val === 'true') answers[key] = true;
      else if (val === 'false') answers[key] = false;
    }
    return answers;
  }

  function highlightMisalignedQuestions(answers) {
    for (const [key, expectedVal] of Object.entries(EXPECTED)) {
      const fieldset = quizForm.querySelector(`[data-question="${key}"]`);
      if (!fieldset) continue;
      const misaligned = answers[key] !== expectedVal;
      fieldset.classList.toggle('is-misaligned', misaligned);
    }
  }

  function renderRemediation(notes, answers) {
    highlightMisalignedQuestions(answers);
    const items = notes.map((note) => {
      const li = document.createElement('li');
      li.className = 'nitpick-item';
      const p = document.createElement('p');
      p.className = 'nitpick-comment';
      p.textContent = note;
      li.appendChild(p);
      return li;
    });
    remediationList.replaceChildren(...items);
    remediationBox.hidden = false;
    remediationBox.focus();
  }

  function renderCredential(cred) {
    remediationBox.hidden = true;
    credScoreBanner.textContent = `EXAM PASSED · ${cred.score || '5/5 (100% VELOCITY ALIGNED)'}`;
    credTitle.textContent = cred.certificationName;
    credRecipientName.textContent = cred.recipientName;

    if (cred.recipientRole) {
      credRecipientRole.textContent = cred.recipientRole;
      credRecipientRole.hidden = false;
    } else {
      credRecipientRole.hidden = true;
    }

    credIdLabel.textContent = `CREDENTIAL ID: ${cred.certId}`;
    credDateLabel.textContent = `ISSUED: ${cred.issuedAtUtc}`;

    verifyInlineLink.href = cred.verifyUrl;
    linkedInAddCertBtn.href = cred.linkedInAddCertUrl;
    linkedInSharePostBtn.href = cred.linkedInSharePostUrl;
    captionBox.value = cred.suggestedPostText || '';
    copyFeedback.textContent = '';

    quizCard.hidden = true;
    credentialPanel.hidden = false;
    credentialPanel.focus();
  }

  quizForm.addEventListener('submit', async (e) => {
    e.preventDefault();
    const name = nameInput.value.trim();
    if (!name) {
      nameInput.focus();
      return;
    }

    const answers = collectAnswers();
    submitBtn.disabled = true;
    submitBtn.textContent = 'Grading & Registering Credential…';

    try {
      const resp = await fetch('/api/certifications', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          name,
          role: roleInput.value.trim() || null,
          answers
        })
      });

      const data = await resp.json();
      if (!resp.ok) {
        throw new Error(data.error || `Request failed with HTTP ${resp.status}`);
      }

      if (!data.passed) {
        renderRemediation(data.remediation || ['Review your responses and try again.'], answers);
        return;
      }

      renderCredential(data.credential);
    } catch (err) {
      renderRemediation([err.message || 'Could not reach credential registry.'], answers);
    } finally {
      submitBtn.disabled = false;
      submitBtn.textContent = 'Grade Exam & Issue Credential';
    }
  });

  async function copyCaptionToClipboard(message) {
    if (!captionBox.value) return;
    try {
      await navigator.clipboard.writeText(captionBox.value);
      copyFeedback.textContent = message;
    } catch {
      captionBox.select();
      copyFeedback.textContent = 'Caption selected—press Ctrl+C to copy.';
    }
  }

  copyCaptionBtn.addEventListener('click', () => {
    copyCaptionToClipboard('Caption copied! Paste it into your LinkedIn post.');
  });

  // Also auto-copy the post caption when they click "Share Post on LinkedIn" so they can paste right into LinkedIn's composer!
  linkedInSharePostBtn.addEventListener('click', () => {
    copyCaptionToClipboard('Post caption copied to clipboard—paste (Ctrl+V) into LinkedIn!');
  });

  retakeBtn.addEventListener('click', () => {
    credentialPanel.hidden = true;
    quizCard.hidden = false;
    quizForm.reset();
    remediationBox.hidden = true;
    quizForm.querySelectorAll('.is-misaligned').forEach((el) => el.classList.remove('is-misaligned'));
    nameInput.focus();
  });
})();

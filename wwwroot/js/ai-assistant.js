/**
 * GDC Madyan Swat - Intelligent Multilingual AI Assistant Client
 */
(function () {
    'use strict';

    let currentConversationId = null;
    let currentLanguage = '0'; // 0 = Auto, 1 = English, 2 = Urdu, 3 = RomanUrdu
    let userRole = 'Guest';
    let isWaitingResponse = false;

    // DOM Elements
    let fabBtn, container, closeBtn, newChatBtn, messagesList, chatInput, sendBtn, langSelect, roleBadge;

    document.addEventListener('DOMContentLoaded', initAiAssistant);

    function initAiAssistant() {
        fabBtn = document.getElementById('gdcAiFab');
        container = document.getElementById('gdcAiContainer');
        closeBtn = document.getElementById('gdcAiCloseBtn');
        newChatBtn = document.getElementById('gdcAiNewChatBtn');
        messagesList = document.getElementById('gdcAiMessages');
        chatInput = document.getElementById('gdcAiInput');
        sendBtn = document.getElementById('gdcAiSendBtn');
        langSelect = document.getElementById('gdcAiLangSelect');
        roleBadge = document.getElementById('gdcAiRoleBadge');

        if (!fabBtn || !container) return;

        // Restore cached conversation ID from session
        const savedConvId = sessionStorage.getItem('gdc_ai_conversation_id');
        if (savedConvId) {
            currentConversationId = parseInt(savedConvId, 10);
        }

        // Event listeners
        fabBtn.addEventListener('click', toggleAiAssistant);
        closeBtn.addEventListener('click', closeAiAssistant);
        if (newChatBtn) newChatBtn.addEventListener('click', startNewChat);

        sendBtn.addEventListener('click', sendMessage);
        chatInput.addEventListener('keydown', function (e) {
            if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                sendMessage();
            }
        });

        chatInput.addEventListener('input', autoResizeInput);

        if (langSelect) {
            langSelect.addEventListener('change', function () {
                currentLanguage = langSelect.value;
                setLanguagePreference(currentLanguage);
            });
        }

        // Fetch initial greeting
        loadInitialGreeting();
    }

    function toggleAiAssistant() {
        const isOpen = container.classList.contains('open');
        if (isOpen) {
            closeAiAssistant();
        } else {
            container.classList.add('open');
            fabBtn.style.display = 'none';
            chatInput.focus();
            scrollToBottom();
        }
    }

    function closeAiAssistant() {
        container.classList.remove('open');
        fabBtn.style.display = 'flex';
    }

    function autoResizeInput() {
        chatInput.style.height = 'auto';
        chatInput.style.height = Math.min(chatInput.scrollHeight, 100) + 'px';
    }

    async function loadInitialGreeting() {
        try {
            const res = await fetch('/AiAssistant/InitialGreeting?preference=' + currentLanguage);
            if (!res.ok) return;
            const data = await res.json();
            userRole = data.role || 'Guest';

            if (roleBadge) {
                roleBadge.textContent = userRole;
            }

            // Only show greeting if message list is empty
            if (messagesList && messagesList.children.length === 0) {
                appendMessage('assistant', data.greeting, data.detectedLanguage);
                showInitialChips(userRole, data.detectedLanguage);
            }
        } catch (err) {
            console.error('Failed to load AI greeting:', err);
        }
    }

    function showInitialChips(role, lang) {
        let chips = [];
        if (lang === 'ur') {
            chips = role === 'Student'
                ? ["میری حاضری کی تفصیلات دکھائیں", "میرا موجودہ CGPA کیا ہے؟", "کیا کوئی فیس بقایا ہے؟", "میرا ٹائم ٹیبل کیا ہے؟"]
                : role === 'Teacher'
                ? ["میری آج کی کلاسز اور شیڈول", "کم حاضری (<75%) والے طلباء", "مضامین کی کارکردگی"]
                : role === 'Admin'
                ? ["کالج کا مجموعی جائزہ", "داخلہ شماریات اور درخواستیں", "فیس کلیکشن تجزیہ"]
                : ["بی ایس پروگرامز کی اہلیت", "لازمی دستاویزات", "میری درخواست ٹریک کریں"];
        } else if (lang === 'ur-roman') {
            chips = role === 'Student'
                ? ["Meri attendance percentage", "Mera CGPA aur results", "Fees pending balance", "Mera timetable"]
                : role === 'Teacher'
                ? ["Mera class schedule", "Short attendance (<75%) list", "Subject pass rate"]
                : role === 'Admin'
                ? ["College overview stats", "Admissions summary", "Fees collection rate"]
                : ["BS programs eligibility", "Required documents", "Track my application"];
        } else {
            chips = role === 'Student'
                ? ["What is my attendance percentage?", "Show my GPA and results", "Any pending fee balance?", "Show my class timetable"]
                : role === 'Teacher'
                ? ["Show my teaching schedule", "Low attendance (<75%) students", "Subject performance statistics"]
                : role === 'Admin'
                ? ["Show college overview", "Admission analytics", "Fee collection overview"]
                : ["What BS programs are offered?", "Admission eligibility criteria", "Required documents list", "Track my application"];
        }

        renderChips(chips);
    }

    function renderChips(chips) {
        // Remove existing chips
        const existing = messagesList.querySelector('.gdc-ai-chips-wrapper');
        if (existing) existing.remove();

        if (!chips || chips.length === 0) return;

        const wrapper = document.createElement('div');
        wrapper.className = 'gdc-ai-chips-wrapper gdc-ai-chips mt-2';

        chips.forEach(text => {
            const chip = document.createElement('button');
            chip.type = 'button';
            chip.className = 'gdc-ai-chip';
            chip.textContent = text;
            chip.addEventListener('click', () => {
                chatInput.value = text;
                sendMessage();
            });
            wrapper.appendChild(chip);
        });

        messagesList.appendChild(wrapper);
        scrollToBottom();
    }

    async function sendMessage() {
        const text = chatInput.value.trim();
        if (!text || isWaitingResponse) return;

        // Clear input
        chatInput.value = '';
        chatInput.style.height = 'auto';

        // Append user bubble
        appendMessage('user', text);

        // Remove old chips
        const existing = messagesList.querySelector('.gdc-ai-chips-wrapper');
        if (existing) existing.remove();

        // Show typing indicator
        const typingEl = showTypingIndicator();
        isWaitingResponse = true;
        sendBtn.disabled = true;

        try {
            const payload = {
                message: text,
                conversationId: currentConversationId,
                languagePreference: parseInt(currentLanguage, 10),
                applicantTrackingId: window.gdcApplicantTrackingId || null
            };

            const response = await fetch('/AiAssistant/Chat', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(payload)
            });

            typingEl.remove();

            if (!response.ok) {
                appendMessage('assistant', 'Sorry, I encountered a server error. Please try again in a few moments.');
                return;
            }

            const data = await response.json();

            if (data.conversationId) {
                currentConversationId = data.conversationId;
                sessionStorage.setItem('gdc_ai_conversation_id', currentConversationId);
            }

            if (data.success) {
                appendMessage('assistant', data.message, data.detectedLanguage, data.chartData);

                if (data.suggestedFollowUps && data.suggestedFollowUps.length > 0) {
                    renderChips(data.suggestedFollowUps);
                }
            } else {
                appendMessage('assistant', data.errorMessage || 'An unexpected error occurred.');
            }

        } catch (err) {
            console.error('AI chat error:', err);
            typingEl.remove();
            appendMessage('assistant', 'Network connection interrupted. Please verify your connection.');
        } finally {
            isWaitingResponse = false;
            sendBtn.disabled = false;
            chatInput.focus();
            scrollToBottom();
        }
    }

    function appendMessage(sender, content, lang = 'en', chartData = null) {
        const msgDiv = document.createElement('div');
        msgDiv.className = `gdc-ai-msg gdc-ai-msg-${sender}`;

        const avatar = document.createElement('div');
        avatar.className = 'gdc-ai-msg-avatar';
        avatar.innerHTML = sender === 'user' ? '<i class="bi bi-person-fill"></i>' : '<i class="bi bi-robot"></i>';

        const bubble = document.createElement('div');
        bubble.className = 'gdc-ai-msg-bubble';

        if (lang === 'ur') {
            bubble.classList.add('gdc-ai-msg-urdu');
        }

        bubble.innerHTML = formatMarkdown(content);

        // Chart rendering if data present
        if (chartData) {
            const chartCanvas = document.createElement('canvas');
            chartCanvas.style.maxWidth = '100%';
            chartCanvas.style.marginTop = '10px';
            bubble.appendChild(chartCanvas);

            setTimeout(() => {
                renderChart(chartCanvas, chartData);
            }, 100);
        }

        msgDiv.appendChild(avatar);
        msgDiv.appendChild(bubble);

        messagesList.appendChild(msgDiv);
        scrollToBottom();
    }

    function showTypingIndicator() {
        const typingDiv = document.createElement('div');
        typingDiv.className = 'gdc-ai-msg gdc-ai-msg-bot';
        typingDiv.id = 'gdcAiTyping';

        const avatar = document.createElement('div');
        avatar.className = 'gdc-ai-msg-avatar';
        avatar.innerHTML = '<i class="bi bi-robot"></i>';

        const bubble = document.createElement('div');
        bubble.className = 'gdc-ai-msg-bubble';
        bubble.innerHTML = `
            <div class="gdc-ai-typing">
                <span class="gdc-ai-typing-dot"></span>
                <span class="gdc-ai-typing-dot"></span>
                <span class="gdc-ai-typing-dot"></span>
            </div>`;

        typingDiv.appendChild(avatar);
        typingDiv.appendChild(bubble);

        messagesList.appendChild(typingDiv);
        scrollToBottom();
        return typingDiv;
    }

    function startNewChat() {
        currentConversationId = null;
        sessionStorage.removeItem('gdc_ai_conversation_id');
        messagesList.innerHTML = '';
        loadInitialGreeting();
    }

    async function setLanguagePreference(pref) {
        try {
            await fetch('/AiAssistant/SetLanguagePreference', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ preferredLanguage: parseInt(pref, 10) })
            });
        } catch (e) {
            // silent catch
        }
    }

    function scrollToBottom() {
        if (messagesList) {
            messagesList.scrollTop = messagesList.scrollHeight;
        }
    }

    function formatMarkdown(text) {
        if (!text) return '';

        // Escape HTML
        let html = text
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;');

        // Alerts (> [!NOTE], > [!TIP], > [!WARNING])
        html = html.replace(/^>\s*\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*([\s\S]*?)(?=(^[^>])|\Z)/gim, function (_, type, content) {
            const badgeClass = type === 'WARNING' || type === 'CAUTION' ? 'warning' : type === 'TIP' ? 'success' : 'info';
            return `<div class="alert alert-${badgeClass} p-2 my-2 small rounded-3"><i class="bi bi-info-circle-fill me-1"></i> ${content.replace(/^>\s*/gm, '')}</div>`;
        });

        // Bold (**text**)
        html = html.replace(/\*\*(.*?)\*\*/g, '<strong>$1</strong>');

        // Italic (*text*)
        html = html.replace(/\*(.*?)\*/g, '<em>$1</em>');

        // Inline Code (`code`)
        html = html.replace(/`([^`]+)`/g, '<code>$1</code>');

        // Markdown Tables (| header | ... |)
        html = html.replace(/(?:^\|.+?\|$\n?)+/gm, function (tableBlock) {
            const rows = tableBlock.trim().split('\n');
            let tableHtml = '<table class="table table-sm table-bordered my-2 small"><tbody>';
            rows.forEach((row, idx) => {
                if (row.includes('---')) return; // separator line
                const cols = row.split('|').filter((_, i, arr) => i > 0 && i < arr.length - 1);
                const tag = idx === 0 ? 'th' : 'td';
                tableHtml += '<tr>' + cols.map(c => `<${tag}>${c.trim()}</${tag}>`).join('') + '</tr>';
            });
            tableHtml += '</tbody></table>';
            return tableHtml;
        });

        // Lists (- item)
        html = html.replace(/^\s*-\s+(.*)$/gm, '<li>$1</li>');
        html = html.replace(/(<li>[\s\S]*?<\/li>)/g, '<ul class="mb-2 ps-3">$1</ul>');
        html = html.replace(/<\/ul>\s*<ul class="mb-2 ps-3">/g, '');

        // Paragraphs / Linebreaks
        html = html.replace(/\n\n+/g, '</p><p>').replace(/\n/g, '<br/>');

        return `<p>${html}</p>`;
    }

    function renderChart(canvas, data) {
        if (typeof Chart === 'undefined') return;

        try {
            new Chart(canvas, {
                type: data.type || 'bar',
                data: data.data || data,
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    plugins: {
                        legend: { position: 'bottom' }
                    }
                }
            });
        } catch (e) {
            console.error('Failed to render inline chart:', e);
        }
    }

})();

const welcomeScreen = document.getElementById('welcomeScreen');
const editorScreen = document.getElementById('editorScreen');
const userNameInput = document.getElementById('userName');
const roomNameInput = document.getElementById('roomName');
const languageInput = document.getElementById('language');
const roomCodeInput = document.getElementById('roomCodeInput');
const welcomeMessage = document.getElementById('welcomeMessage');
const editor = document.getElementById('codeEditor');
const lineNumbers = document.getElementById('lineNumbers');
const connectionStatus = document.getElementById('connectionStatus');
const saveStatus = document.getElementById('saveStatus');
const participantsList = document.getElementById('participantsList');
const participantCount = document.getElementById('participantCount');

let socket = null;
let activeRoom = null;
let activeUserName = '';
let sendTimer = null;
let remoteUpdate = false;

const languageNames = {
    csharp: 'C#',
    javascript: 'JavaScript',
    python: 'Python',
    java: 'Java',
    html: 'HTML'
};

const fileNames = {
    csharp: 'main.cs',
    javascript: 'main.js',
    python: 'main.py',
    java: 'Main.java',
    html: 'index.html'
};

function showMessage(message, isError = true) {
    welcomeMessage.textContent = message;
    welcomeMessage.style.color = isError ? '#ff9a9a' : '#79d9a9';
}

function getUserName() {
    return userNameInput.value.trim().slice(0, 24);
}

async function createRoom() {
    const userName = getUserName();
    if (!userName) {
        showMessage('Сначала укажите своё имя.');
        userNameInput.focus();
        return;
    }

    const name = roomNameInput.value.trim();
    if (!name) {
        showMessage('Укажите название комнаты.');
        roomNameInput.focus();
        return;
    }

    setCreateBusy(true);
    try {
        const response = await fetch('/api/rooms', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ name, language: languageInput.value })
        });
        const data = await response.json();
        if (!response.ok) throw new Error(data.message || 'Не удалось создать комнату.');
        await openRoom(data.Code || data.code, userName);
    } catch (error) {
        showMessage(error.message || 'Ошибка при создании комнаты.');
    } finally {
        setCreateBusy(false);
    }
}

async function joinRoom() {
    const userName = getUserName();
    const code = roomCodeInput.value.trim().toUpperCase();
    if (!userName) {
        showMessage('Сначала укажите своё имя.');
        userNameInput.focus();
        return;
    }
    if (!code) {
        showMessage('Введите код приглашения.');
        roomCodeInput.focus();
        return;
    }
    await openRoom(code, userName);
}

async function openRoom(code, userName) {
    showMessage('Подключение к комнате...', false);
    try {
        const response = await fetch(`/api/rooms/${encodeURIComponent(code)}`);
        const room = await response.json();
        if (!response.ok) throw new Error(room.message || 'Комната не найдена.');
        startEditor(room, userName);
    } catch (error) {
        showMessage(error.message || 'Не удалось открыть комнату.');
    }
}

function startEditor(room, userName) {
    activeRoom = room;
    activeUserName = userName;
    welcomeScreen.classList.add('hidden');
    editorScreen.classList.remove('hidden');

    const roomCode = room.Code || room.code;
    const roomName = room.Name || room.name;
    const language = room.Language || room.language || 'csharp';
    const content = room.CodeContent ?? room.codeContent ?? '';

    document.getElementById('roomTitle').textContent = roomName;
    document.getElementById('roomCodeLabel').textContent = roomCode;
    document.getElementById('languageLabel').textContent = languageNames[language] || language;
    document.getElementById('fileName').textContent = fileNames[language] || 'main.txt';
    document.getElementById('tabFileName').textContent = fileNames[language] || 'main.txt';
    editor.value = content;
    updateLineNumbers();
    history.replaceState(null, '', `/?room=${encodeURIComponent(roomCode)}`);
    connectWebSocket(roomCode, userName);
}

function connectWebSocket(roomCode, userName) {
    if (socket) socket.close();
    const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const url = `${protocol}//${window.location.host}/ws?room=${encodeURIComponent(roomCode)}&name=${encodeURIComponent(userName)}`;
    socket = new WebSocket(url);

    socket.addEventListener('open', () => setConnectionStatus('Подключено', true));
    socket.addEventListener('message', event => {
        const message = JSON.parse(event.data);
        if (message.type === 'joined') {
            editor.value = message.content || '';
            updateLineNumbers();
            renderParticipants(message.participants || []);
            setConnectionStatus('Подключено', true);
        } else if (message.type === 'participants') {
            renderParticipants(message.participants || []);
        } else if (message.type === 'codeChanged') {
            applyRemoteCode(message.content || '');
            saveStatus.textContent = `Обновлено участником: ${message.userName}`;
        } else if (message.type === 'saved') {
            saveStatus.textContent = 'Все изменения сохранены';
        }
    });
    socket.addEventListener('close', () => setConnectionStatus('Нет соединения', false));
    socket.addEventListener('error', () => setConnectionStatus('Ошибка соединения', false));
}

function applyRemoteCode(content) {
    const start = editor.selectionStart;
    const end = editor.selectionEnd;
    remoteUpdate = true;
    editor.value = content;
    const safeStart = Math.min(start, content.length);
    const safeEnd = Math.min(end, content.length);
    editor.setSelectionRange(safeStart, safeEnd);
    remoteUpdate = false;
    updateLineNumbers();
}

function sendCode() {
    if (remoteUpdate || !socket || socket.readyState !== WebSocket.OPEN) return;
    socket.send(JSON.stringify({ type: 'edit', content: editor.value }));
    saveStatus.textContent = 'Сохранение...';
}

function updateLineNumbers() {
    const count = Math.max(1, editor.value.split('\n').length);
    lineNumbers.textContent = Array.from({ length: count }, (_, index) => index + 1).join('\n');
}

function renderParticipants(names) {
    participantCount.textContent = names.length;
    participantsList.replaceChildren();
    names.forEach(name => {
        const item = document.createElement('div');
        item.className = 'participant';
        const avatar = document.createElement('span');
        avatar.className = 'avatar';
        avatar.textContent = (name || '?').trim().charAt(0).toUpperCase();
        const label = document.createElement('span');
        label.textContent = name;
        item.append(avatar, label);
        participantsList.append(item);
    });
}

function setConnectionStatus(text, connected) {
    connectionStatus.textContent = '';
    const dot = document.createElement('span');
    dot.className = 'status-dot';
    connectionStatus.append(dot, document.createTextNode(text));
    connectionStatus.classList.toggle('connected', connected);
}

function setCreateBusy(isBusy) {
    const button = document.getElementById('createRoomButton');
    button.disabled = isBusy;
    button.textContent = isBusy ? 'Создание...' : 'Создать комнату';
}

editor.addEventListener('input', () => {
    updateLineNumbers();
    if (remoteUpdate) return;
    saveStatus.textContent = 'Есть несохранённые изменения';
    clearTimeout(sendTimer);
    sendTimer = setTimeout(sendCode, 250);
});

editor.addEventListener('scroll', () => {
    lineNumbers.scrollTop = editor.scrollTop;
});

document.getElementById('createRoomButton').addEventListener('click', createRoom);
document.getElementById('joinRoomButton').addEventListener('click', joinRoom);
document.getElementById('copyLinkButton').addEventListener('click', async () => {
    try {
        await navigator.clipboard.writeText(window.location.href);
        document.getElementById('copyLinkButton').textContent = 'Ссылка скопирована';
        setTimeout(() => document.getElementById('copyLinkButton').textContent = 'Копировать ссылку', 1600);
    } catch {
        saveStatus.textContent = 'Не удалось скопировать ссылку';
    }
});
document.getElementById('leaveButton').addEventListener('click', () => {
    if (socket) socket.close();
    socket = null;
    editorScreen.classList.add('hidden');
    welcomeScreen.classList.remove('hidden');
    history.replaceState(null, '', '/');
});
document.getElementById('homeLink').addEventListener('click', event => {
    event.preventDefault();
    document.getElementById('leaveButton').click();
});
roomCodeInput.addEventListener('input', () => {
    roomCodeInput.value = roomCodeInput.value.toUpperCase().replace(/[^A-Z0-9]/g, '');
});
roomCodeInput.addEventListener('keydown', event => {
    if (event.key === 'Enter') joinRoom();
});

const requestedRoom = new URLSearchParams(window.location.search).get('room');
if (requestedRoom) roomCodeInput.value = requestedRoom.toUpperCase();

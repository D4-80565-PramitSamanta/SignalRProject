// SignalR Connection Setup
const connection = new signalR.HubConnectionBuilder().withUrl("/roomHub").withAutomaticReconnect().build();

let rooms = [];
let isAdmin = false;
let hasJoined = false;
let currentUserName = "Guest";

// Connection events
connection.onreconnecting(() => {
    updateConnectionStatus(false);
});

connection.onreconnected(() => {
    updateConnectionStatus(true);
    showNotification("Reconnected to server");
});

connection.onclose(() => {
    updateConnectionStatus(false);
});

// Admin access events
connection.on("AdminAccessGranted", () => {
    isAdmin = true;
    hasJoined = true;
    const nameWrapper = document.getElementById('userNameWrapper');
    if (nameWrapper) {
        nameWrapper.style.display = 'none';
    }
    document.getElementById('userRole').textContent = 'Admin Mode - Full Access';
    document.getElementById('userRole').style.color = '#fbbf24';
    document.getElementById('adminLoginBox').style.display = 'none';
    showNotification("Welcome Admin! You have full access.");
});

connection.on("AdminAccessDenied", () => {
    showNotification("Invalid admin password", true);
});

connection.on("ReceiveRooms", (receivedRooms) => {
    rooms = receivedRooms;
    renderRooms();
});

connection.on("RoomStatusChanged", (updatedRoom, notificationMessage) => {
    const index = rooms.findIndex(r => r.id === updatedRoom.id);
    if (index !== -1) {
        rooms[index] = updatedRoom;
        renderRooms();

        if (notificationMessage) {
            showNotification(notificationMessage);
        }
    }
});

connection.on("BookingFailed", (roomId, message) => {
    showNotification(message, true);
});

// Helper Functions
function updateConnectionStatus(isConnected) {
    const statusEl = document.getElementById('connectionStatus');
    if (isConnected) {
        statusEl.className = 'status-indicator connected';
        statusEl.textContent = '● Connected - Real-time updates active';
    } else {
        statusEl.className = 'status-indicator disconnected';
        statusEl.textContent = '● Disconnected - Attempting to reconnect...';
    }
}

function showAdminLogin() {
    document.getElementById('adminLoginBox').style.display = 'block';
}

async function joinAsAdmin() {
    const password = document.getElementById('adminPassword').value;
    await connection.invoke("JoinAsAdmin", password);
}

async function joinAsGuest() {
    isAdmin = false;
    hasJoined = true;
    const nameInput = document.getElementById('userName');
    currentUserName = nameInput.value || 'Guest';

    // lock name after join
    nameInput.readOnly = true;
    nameInput.style.background = '#e5e7eb';
    nameInput.style.cursor = 'not-allowed';
    currentUserName = document.getElementById('userName').value || 'Guest';
    document.getElementById('userRole').textContent = '👤 Guest Mode - Limited Access';
    document.getElementById('userRole').style.color = '#4ade80';
    document.getElementById('adminLoginBox').style.display = 'none';
    await connection.invoke("JoinAsGuest", currentUserName);
    showNotification("Joined as Guest");
}

function renderRooms() {
    if (!hasJoined) return;

    const grid = document.getElementById('roomsGrid');
    grid.innerHTML = rooms.map(room => {
        const statusClass = ['available', 'booking', 'booked', 'maintenance'][room.status];
        const statusText = ['Available', 'Booking...', 'Booked', 'Maintenance'][room.status];

        let actionButtons = '';
        if (room.status === 0) { // Available
            if (isAdmin) {
                actionButtons = `
                    <button class="btn btn-maintenance" onclick="setMaintenance(${room.id}, true)">Maintenance</button>
                `;
            } else {
                if (room.availableCount > 0) {
                    actionButtons = `
                        <button class="btn btn-book" onclick="startBooking(${room.id})">Book Now</button>
                    `;
                } else {
                    actionButtons = `
                        <button class="btn btn-book" disabled>Sold Out</button>
                    `;
                }
            }
        } else if (room.status === 1) { // Booking
            if (!isAdmin && room.currentBookingUser === currentUserName) {
                actionButtons = `
            <button class="btn btn-book" onclick="completeBooking(${room.id})">Complete Booking</button>
            <button class="btn btn-cancel" onclick="cancelBooking(${room.id})">Cancel</button>
        `;
            } else {
                actionButtons = `
            <button class="btn btn-book" disabled>Booking in progress</button>
        `;
            }
        }
        //else if (room.status === 2) { // Booked
        //    if (isAdmin) {
        //        actionButtons = `
        //            <button class="btn btn-cancel" onclick="cancelBooking(${room.id})">Check Out</button>
        //        `;
        //    } else {
        //        actionButtons = `
        //            <button class="btn btn-cancel" disabled>Booked</button>
        //        `;
        //    }
        //}
        else if (room.status === 3) { // Maintenance
            if (isAdmin) {
                actionButtons = `
                    <button class="btn btn-book" onclick="setMaintenance(${room.id}, false)">Mark Available</button>
                `;
            } else {
                actionButtons = `
                    <button class="btn btn-maintenance" disabled>Under Maintenance</button>
                `;
            }
        }

        // Only show booking details to admins
        const bookedInfo = (isAdmin && room.bookedBy) ? `
            <div class="room-booked-by">Booked by: ${room.bookedBy}</div>
            ${room.bookedAt ? `<div class="room-booked-by">Time: ${new Date(room.bookedAt).toLocaleString()}</div>` : ''}
        ` : '';

        // Show who is currently booking (only for admins)
        const bookingInfo = (isAdmin && room.currentBookingUser) ? `
            <div class="room-booked-by">Currently booking: ${room.currentBookingUser}</div>
        ` : '';

        const historyTooltip =
            (isAdmin && room.bookingHistory && room.bookingHistory.length)
                ? `
            <div class="booking-history">
                ${room.bookingHistory.map(b =>
                    `<div>${b.userName} — ${new Date(b.bookedAt).toLocaleString()}</div>`
                ).join('')}
            </div>
          `
                : '';

        // Show available count
        const availableInfo = `
            <div class="room-type">Available: ${room.availableCount}</div>
        `;

        return `
    <div class="room-card ${statusClass}">
        <div class="room-header">
            <div class="room-number">Room ${room.roomNumber}</div>
            <div class="room-status status-${statusClass}">${statusText}</div>
        </div>

        ${historyTooltip}

        <div class="room-details">
            <div class="room-type">${room.type}</div>
            <div class="room-price">${room.pricePerNight}/night</div>
            ${availableInfo}
            ${bookingInfo}
            ${bookedInfo}
        </div>
        <div class="room-actions">
            ${actionButtons}
        </div>
    </div>
`;

    }).join('');
}

// SignalR Hub Methods
async function startBooking(roomId) {
    if (!hasJoined) {
        showNotification("Please join as Guest or Admin first", true);
        return;
    }
    const userName = document.getElementById('userName').value || 'Guest';
    await connection.invoke("StartBooking", roomId, userName);
}

async function completeBooking(roomId) {
    await connection.invoke("CompleteBooking", roomId);
}

//async function cancelBooking(roomId) {
//    await connection.invoke("CancelBooking", roomId);
//}

async function setMaintenance(roomId, isMaintenance) {
    await connection.invoke("SetMaintenance", roomId, isMaintenance);
}

function showNotification(message, isError = false) {
    const notification = document.createElement('div');
    notification.className = 'notification';
    notification.style.background = isError ? '#fee2e2' : '#d1fae5';
    notification.style.color = isError ? '#991b1b' : '#065f46';
    notification.textContent = message;
    document.body.appendChild(notification);

    setTimeout(() => {
        notification.style.animation = 'slideIn 0.3s ease-out reverse';
        setTimeout(() => notification.remove(), 300);
    }, 3000);
}

// Start connection when script loads
connection.start()
    .then(() => {
        updateConnectionStatus(true);
        console.log("Connected to SignalR hub");
    })
    .catch(err => {
        console.error(err);
        updateConnectionStatus(false);
    });
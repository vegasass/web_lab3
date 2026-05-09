const backendUrl = "https://localhost:9000";

const loginBtn = document.getElementById("loginBtn");
const userInfoBtn = document.getElementById("userInfoBtn");
const clearBtn = document.getElementById("clearBtn");
const result = document.getElementById("result");

const websocketBtn = document.getElementById("websocketBtn");
const websocketArea = document.getElementById("websocketTextArea");
const websocketStatus = document.getElementById("websocketResult");
const priceTableBody = document.getElementById("priceTableBody");
const websocketForm = document.getElementById("websocketForm");
const disconnectWebsocketBtn = document.getElementById("disconnectWebsocketBtn");

let socket = null;
let prices = {};


const protoRoot = protobuf.Root.fromJSON({
    nested: {
        SubscriptionRequest: {
            fields: {
                symbols: {
                    rule: "repeated",
                    type: "string",
                    id: 1
                }
            }
        },
        MarketUpdate: {
            fields: {
                symbol: { type: "string", id: 1 },
                price: { type: "string", id: 2 },
                eventTime: { type: "int64", id: 3 }
            }
        }
    }
});

const SubscriptionRequest = protoRoot.lookupType("SubscriptionRequest");

function sendSubscription() {
    if (!socket || socket.readyState !== WebSocket.OPEN) {
        websocketStatus.textContent = "WebSocket не підключений";
        return;
    }

    const symbols = websocketArea.value
        .split(",")
        .map(symbol => symbol.trim().toLowerCase())
        .filter(symbol => symbol.length > 0);

    const message = SubscriptionRequest.create({
        symbols: symbols
    });

    const bytes = SubscriptionRequest.encode(message).finish();

    socket.send(bytes);
}

loginBtn.addEventListener("click", () => {
    window.location.href = `${backendUrl}/login`;
});


const MarketUpdate = protoRoot.lookupType("MarketUpdate");

websocketBtn.addEventListener("click", () => {
    if (socket && socket.readyState === WebSocket.OPEN) {
        const symbols = websocketArea.value.trim();
        socket.send(symbols);
        return;
    }

    socket = new WebSocket("wss://localhost:9000/ws");
    
    socket.binaryType = "arraybuffer";

    socket.onopen = () => {
        websocketStatus.textContent = "WebSocket підключений";

        sendSubscription();
    };  

    socket.onmessage = (event) => {
        try {
            const bytes = new Uint8Array(event.data);
            const update = MarketUpdate.decode(bytes);

            const symbol = update.symbol;
            const price = update.price;
            const time = new Date(Number(update.eventTime)).toLocaleTimeString();

            prices[symbol] = {
                price: price,
                time: time
            };

            renderPrices();
        } catch (error) {
            console.error(error);
        }
    };

    socket.onerror = (error) => {
        websocketStatus.textContent = "WebSocket помилка" + (error.message ? ": " + error.message : "");
    };

    socket.onclose = (event) => {
        websocketStatus.textContent = "WebSocket закритий";
    };
});

function renderPrices() {
    priceTableBody.innerHTML = "";

    for (const symbol in prices) {
        const row = document.createElement("tr");

        const symbolCell = document.createElement("td");
        symbolCell.textContent = symbol;

        const priceCell = document.createElement("td");
        priceCell.textContent = prices[symbol].price;

        const timeCell = document.createElement("td");
        timeCell.textContent = prices[symbol].time;

        row.appendChild(symbolCell);
        row.appendChild(priceCell);
        row.appendChild(timeCell);

        priceTableBody.appendChild(row);
    }
}

disconnectWebsocketBtn.addEventListener("click", () => {
    if (!socket || socket.readyState === WebSocket.CLOSED) {

        return;
    }

    socket.close(1000, "User disconnected");
});

userInfoBtn.addEventListener("click", async () => {
    result.textContent = "Loading...";

    try {
        const response = await fetch(`${backendUrl}/user-info`, {
            method: "GET",
            credentials: "include"
        });

        const text = await response.text();

        if (response.status === 401) {
            result.textContent = "Status: 401 Unauthorized\n\n" + text;
            return;
        }

        if (!response.ok) {
            result.textContent = "Error: " + response.status + "\n\n" + text;
            return;
        }

        const data = JSON.parse(text);

        result.textContent = "Status: " + response.status;
        result.textContent += "\n\nName: " + data.claims.name;
        result.textContent += "\nEmail: " + data.claims.email;
        result.textContent += "\nAnother payload: " + JSON.stringify(data, null, 2);
    } catch (error) {
        result.textContent = "Request failed:\n" + error;
    }
});

clearBtn.addEventListener("click", () => {
    result.textContent = "";
    websocketResult.textContent = "WebSocket result cleared";
});
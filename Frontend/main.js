const backendUrl = "https://localhost:9000";

const loginBtn = document.getElementById("loginBtn");
const userInfoBtn = document.getElementById("userInfoBtn");
const clearBtn = document.getElementById("clearBtn");
const result = document.getElementById("result");

loginBtn.addEventListener("click", () => {
    window.location.href = `${backendUrl}/login`;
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
        result.textContent += "\n\n" + "Name: " + data.claims.name;
        result.textContent += "\n" + "Email: " + data.claims.email;
        result.textContent += "\n" + "Another payload: " + JSON.stringify(data, null, 2);
    } catch (error) {
        result.textContent = "Request failed:\n" + error;
    }
});

clearBtn.addEventListener("click", () => {
    result.textContent = "";
});
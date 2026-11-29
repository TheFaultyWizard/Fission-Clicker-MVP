// all the screen logic for the game page, the server decides everything and this just draws it
(function () {
    const pageElement = document.getElementById("page");
    const gridElement = document.getElementById("grid");
    const currencyBarElement = document.getElementById("currency-bar");
    const antiCurrencyBarElement = document.getElementById("anti-currency-bar");
    const eventBarElement = document.getElementById("event-bar");
    const upgradeListElement = document.getElementById("upgrade-list");
    const tooltipElement = document.getElementById("tooltip");

    let currentGridSize = 0;
    let cellElements = [];
    let lastUpgradesSignature = "";
    let hoveredUpgradeId = null;

    // used to ignore answers that arrive late and out of order
    let requestCounter = 0;
    let lastAppliedRequestNumber = 0;

    // ---------- drawing ----------

    function applySnapshot(snapshot) {
        drawCurrencyBar(currencyBarElement, snapshot.normalCurrencies);
        drawCurrencyBar(antiCurrencyBarElement, snapshot.antiCurrencies);
        antiCurrencyBarElement.hidden = !snapshot.showAntiCurrencies;

        drawEventBar(snapshot.comboText, snapshot.recentEvents);
        drawGrid(snapshot.gridSize, snapshot.activePoints);
        drawUpgrades(snapshot.upgrades);
    }

    function drawCurrencyBar(barElement, currencyViews) {
        barElement.replaceChildren();

        for (const currencyView of currencyViews) {
            const currencySpan = document.createElement("span");
            currencySpan.textContent = currencyView.label + ": " + currencyView.amount;
            barElement.appendChild(currencySpan);
        }
    }

    function drawEventBar(comboText, recentEvents) {
        eventBarElement.replaceChildren();

        const comboSpan = document.createElement("span");
        comboSpan.className = "combo-text";
        comboSpan.textContent = comboText;
        eventBarElement.appendChild(comboSpan);

        for (const eventText of recentEvents) {
            const eventSpan = document.createElement("span");
            eventSpan.textContent = eventText;
            eventBarElement.appendChild(eventSpan);
        }
    }

    function drawGrid(gridSize, activePoints) {
        // only rebuild the buttons when the size changes
        if (gridSize !== currentGridSize) {
            currentGridSize = gridSize;
            gridElement.style.setProperty("--grid-size", gridSize);
            gridElement.replaceChildren();
            cellElements = [];

            for (let rowIndex = 0; rowIndex < gridSize; rowIndex++) {
                for (let columnIndex = 0; columnIndex < gridSize; columnIndex++) {
                    const cellElement = document.createElement("button");
                    cellElement.type = "button";
                    cellElement.className = "cell";
                    cellElement.dataset.column = columnIndex;
                    cellElement.dataset.row = rowIndex;
                    gridElement.appendChild(cellElement);
                    cellElements.push(cellElement);
                }
            }
        }

        for (const cellElement of cellElements) {
            cellElement.classList.remove("active");
        }

        for (const activePoint of activePoints) {
            cellElements[activePoint.row * currentGridSize + activePoint.column].classList.add("active");
        }
    }

    function drawUpgrades(upgradeCards) {
        // skip the rebuild if nothing about the cards changed
        const upgradesSignature = JSON.stringify(upgradeCards);
        if (upgradesSignature === lastUpgradesSignature) {
            return;
        }
        lastUpgradesSignature = upgradesSignature;

        upgradeListElement.replaceChildren();

        for (const upgradeCard of upgradeCards) {
            const cardElement = document.createElement("div");
            cardElement.className = "upgrade-card" + (upgradeCard.canAfford ? "" : " unaffordable");
            cardElement.dataset.upgradeId = upgradeCard.id;
            cardElement.dataset.description = upgradeCard.description;

            const titleElement = document.createElement("div");
            titleElement.className = "card-title";

            const nameElement = document.createElement("span");
            nameElement.textContent = upgradeCard.name;

            const levelElement = document.createElement("span");
            levelElement.className = "card-level";
            levelElement.textContent = upgradeCard.levelText;

            titleElement.appendChild(nameElement);
            titleElement.appendChild(levelElement);

            const costElement = document.createElement("div");
            costElement.className = "card-cost";
            costElement.textContent = "cost: " + upgradeCard.costText;

            const valueElement = document.createElement("div");
            valueElement.className = "card-value";
            valueElement.textContent = upgradeCard.valueText;

            cardElement.appendChild(titleElement);
            cardElement.appendChild(costElement);
            cardElement.appendChild(valueElement);
            upgradeListElement.appendChild(cardElement);
        }

        refreshTooltipAfterRedraw();
    }

    // ---------- talking to the server ----------

    async function sendRequest(url, bodyObject) {
        requestCounter++;
        const thisRequestNumber = requestCounter;

        const response = await fetch(url, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(bodyObject)
        });

        if (!response.ok) {
            return;
        }

        const snapshot = await response.json();

        // a newer answer was already drawn, so this one is old news
        if (thisRequestNumber < lastAppliedRequestNumber) {
            return;
        }

        lastAppliedRequestNumber = thisRequestNumber;
        applySnapshot(snapshot);
    }

    // ---------- clicking ----------

    function flashCell(cellElement) {
        cellElement.classList.add("flash");
        setTimeout(function () {
            cellElement.classList.remove("flash");
        }, 120);
    }

    gridElement.addEventListener("click", function (clickEvent) {
        const cellElement = clickEvent.target.closest(".cell");
        if (!cellElement) {
            return;
        }

        flashCell(cellElement);
        sendRequest("/Game/Click", {
            column: Number(cellElement.dataset.column),
            row: Number(cellElement.dataset.row)
        });
    });

    upgradeListElement.addEventListener("click", function (clickEvent) {
        const cardElement = clickEvent.target.closest(".upgrade-card");
        if (!cardElement) {
            return;
        }

        sendRequest("/Game/Buy", { upgradeId: cardElement.dataset.upgradeId });
    });

    // ---------- floating description box ----------

    function moveTooltip(mouseEvent) {
        const gapFromMouse = 14;
        const leftPosition = Math.max(8, mouseEvent.clientX - tooltipElement.offsetWidth - gapFromMouse);
        const topPosition = Math.min(
            mouseEvent.clientY + gapFromMouse,
            window.innerHeight - tooltipElement.offsetHeight - 8
        );

        tooltipElement.style.left = leftPosition + "px";
        tooltipElement.style.top = topPosition + "px";
    }

    upgradeListElement.addEventListener("mouseover", function (mouseEvent) {
        const cardElement = mouseEvent.target.closest(".upgrade-card");
        if (!cardElement) {
            return;
        }

        hoveredUpgradeId = cardElement.dataset.upgradeId;
        tooltipElement.textContent = cardElement.dataset.description;
        tooltipElement.hidden = false;
        moveTooltip(mouseEvent);
    });

    upgradeListElement.addEventListener("mousemove", function (mouseEvent) {
        if (!tooltipElement.hidden) {
            moveTooltip(mouseEvent);
        }
    });

    upgradeListElement.addEventListener("mouseout", function (mouseEvent) {
        const cardElement = mouseEvent.target.closest(".upgrade-card");
        const nextCardElement = mouseEvent.relatedTarget && mouseEvent.relatedTarget.closest
            ? mouseEvent.relatedTarget.closest(".upgrade-card")
            : null;

        // only hide when the mouse really left the card
        if (cardElement && cardElement !== nextCardElement) {
            hoveredUpgradeId = null;
            tooltipElement.hidden = true;
        }
    });

    // the cards get rebuilt sometimes, so keep the box in step or hide it if the card is gone
    function refreshTooltipAfterRedraw() {
        if (hoveredUpgradeId === null) {
            return;
        }

        for (const cardElement of upgradeListElement.children) {
            if (cardElement.dataset.upgradeId === hoveredUpgradeId) {
                tooltipElement.textContent = cardElement.dataset.description;
                return;
            }
        }

        hoveredUpgradeId = null;
        tooltipElement.hidden = true;
    }

    // ---------- start ----------

    applySnapshot(JSON.parse(pageElement.dataset.initialSnapshot));
})();

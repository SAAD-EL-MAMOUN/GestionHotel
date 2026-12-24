for (const canvas of document.querySelectorAll("canvas[data-series]")) {
    const points = JSON.parse(canvas.dataset.series);
    const occupancy = canvas.dataset.unit === "%";
    new Chart(canvas, {
        type: occupancy ? "line" : "bar",
        data: {
            labels: points.map(p => p.label),
            datasets: [{
                label: canvas.dataset.unit,
                data: points.map(p => p.value),
                borderColor: "#286b53",
                backgroundColor: occupancy ? "#286b5329" : "#36745d",
                fill: true,
                pointRadius: 2,
                borderRadius: 4
            }]
        },
        options: {
            maintainAspectRatio: false,
            plugins: { legend: { display: false } },
            scales: { y: { beginAtZero: true, max: occupancy ? 100 : undefined } }
        }
    });
}

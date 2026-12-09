// The "Open flags by rule" bar chart on the Check screen.
//
// The page writes the numbers into a <script type="application/json"> block,
// and this file reads them from there. Keeping data and code apart means no
// C# value is ever pasted into JavaScript.

(function () {
    var dataElement = document.getElementById('flags-by-rule-data');
    var canvas = document.getElementById('flags-by-rule-chart');

    // No open flags: the page shows a sentence instead of the chart.
    if (!dataElement || !canvas) {
        return;
    }

    var rules = JSON.parse(dataElement.textContent);

    var barColor = '#257de0';
    var textColor = '#1f2933';
    var mutedTextColor = '#5f6b7a';
    var gridColor = '#e3e6ea';

    // Chart.js has no built-in way to print the value at the end of a bar
    // without an extra plugin file, so this small plugin draws it.
    var valueAtBarEnd = {
        id: 'valueAtBarEnd',
        afterDatasetsDraw: function (chart) {
            var context = chart.ctx;
            var bars = chart.getDatasetMeta(0).data;

            context.save();
            context.fillStyle = textColor;
            context.font = '600 12px system-ui, -apple-system, "Segoe UI", sans-serif';
            context.textBaseline = 'middle';

            bars.forEach(function (bar, index) {
                context.fillText(rules[index].count, bar.x + 6, bar.y);
            });

            context.restore();
        }
    };

    new Chart(canvas, {
        type: 'bar',
        data: {
            labels: rules.map(function (rule) { return rule.label; }),
            datasets: [{
                label: 'Open flags',
                data: rules.map(function (rule) { return rule.count; }),
                backgroundColor: barColor,
                barThickness: 18,
                // Rounded at the end that shows the value, square at the baseline.
                borderRadius: { topRight: 4, bottomRight: 4 },
                borderSkipped: false
            }]
        },
        options: {
            indexAxis: 'y',              // horizontal bars, so rule names read left to right
            maintainAspectRatio: false,  // fill the height the page gives it
            animation: false,
            layout: { padding: { right: 28 } },   // room for the value after the longest bar
            plugins: {
                legend: { display: false },       // one series: the title already says what it is
                tooltip: { displayColors: false }
            },
            scales: {
                x: {
                    beginAtZero: true,
                    ticks: { precision: 0, color: mutedTextColor },
                    grid: { color: gridColor },
                    border: { display: false }
                },
                y: {
                    ticks: { color: textColor },
                    grid: { display: false },
                    border: { color: gridColor }
                }
            }
        },
        plugins: [valueAtBarEnd]
    });
})();

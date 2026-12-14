jQuery(function ($) {
    $("table[data-meltshop-records]").each(function () {
        var element = this;
        var $table = $(element);
        var title = element.getAttribute("data-meltshop-records");
        var filter = element.getAttribute("data-date-filter");
        var from = "";
        var to = "";
        var $fromDate = $("#fromDate");
        var $toDate = $("#toDate");
        var toDateInput = $toDate[0];
        var exportOptions = { columns: ":not(:last-child)" };
        var bucketDetails = element.hasAttribute("data-bucket-details");

        if (filter) {
            $.fn.dataTable.ext.search.push(function (settings, searchData, index) {
                if (settings.nTable !== element || (!from && !to)) return true;
                var row = settings.aoData[index].nTr;
                var date = row.cells[0].getAttribute("data-order") || "";
                return !!date && (!from || date >= from) && (!to || date <= to);
            });

            if (filter === "month" || filter === "today") {
                var today = $("#toDate").val();
                from = filter === "month" ? today.slice(0, 8) + "01" : today;
                to = today;
                $fromDate.val(from);
            }
        }

        var table = $table.DataTable({
            dom: "Blfrtip",
            pageLength: 10,
            lengthMenu: [[10, 25, 50, 100, -1], [10, 25, 50, 100, "All"]],
            order: [[0, "desc"]],
            autoWidth: false,
            responsive: !bucketDetails,
            columnDefs: [{ targets: -1, orderable: false, searchable: false }],
            buttons: [
                { extend: "excelHtml5", text: "Export Excel", className: "btn-success", title: title, exportOptions: exportOptions },
                { extend: "pdfHtml5", text: "Export PDF", className: "btn-danger", title: title, orientation: "landscape", exportOptions: exportOptions },
                { extend: "print", text: "Print", className: "btn-secondary", title: title, exportOptions: exportOptions }
            ]
        });

        if (filter) {
            $fromDate.add($toDate).on("input", function () {
                toDateInput.setCustomValidity("");
            });

            $("#filterBtn").on("click", function (event) {
                event.preventDefault();
                var nextFrom = $fromDate.val();
                var nextTo = $toDate.val();
                if (nextFrom && nextTo && nextFrom > nextTo) {
                    toDateInput.setCustomValidity("To date must be on or after From date.");
                    toDateInput.reportValidity();
                    return;
                }

                from = nextFrom;
                to = nextTo;
                table.draw();
            });

            $("#clearBtn").on("click", function () {
                $fromDate.add($toDate).val("");
                toDateInput.setCustomValidity("");
                from = to = "";
                table.search("").draw();
            });
        }

        if (bucketDetails) {
            $table.on("click", "tbody tr.group-header", function (event) {
                if ($(event.target).closest("a,button").length) return;
                var row = table.row(this);
                if (row.child.isShown()) {
                    row.child.hide();
                    $(this).removeClass("shown");
                } else {
                    row.child($(this).data("details")).show();
                    $(this).addClass("shown");
                }
            });
        }
    });
});

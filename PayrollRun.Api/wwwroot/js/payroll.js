// Payroll page logic. jQuery calls the Web API with AJAX and updates the page.
// $(function () { ... }) runs once the HTML is ready.
$(function () {
  'use strict';

  // ---- Formatting ------------------------------------------------------------
  // Money is only DISPLAYED here, never calculated: JavaScript numbers are binary
  // floats (0.1 + 0.2 !== 0.3). All arithmetic happens in SQL/C# with DECIMAL.
  // 'en-IN' gives Indian digit grouping: 1,50,903
  const inr = new Intl.NumberFormat('en-IN', {
    style: 'currency', currency: 'INR', minimumFractionDigits: 0, maximumFractionDigits: 2,
  });
  const money = (value) => inr.format(value);
  const monthName = (month) => new Date(2000, month - 1, 1).toLocaleString('en-IN', { month: 'long' });
  const period = (month, year) => `${monthName(month)} ${year}`;
  // The API sends UTC times with an offset; the browser shows them in local time.
  const dateTime = (iso) => (iso ? new Date(iso).toLocaleString('en-IN', { dateStyle: 'medium', timeStyle: 'short' }) : '—');

  // ---- State -----------------------------------------------------------------
  const state = {
    month: Number($('#month').val()),   // pre-selected by the Razor view
    year: Number($('#year').val()),
    page: 1,
    pageSize: Number($('#page-size').val()),
    runExists: null,   // true / false / null = unknown (loading, or load failed)
    loading: false,
    running: false,
  };
  let activeLoad = null; // the in-flight GET, so a newer one can cancel it
  const dialog = $('#confirm-dialog')[0]; // native <dialog> element (jQuery has no showModal())

  // ---- Events ----------------------------------------------------------------
  $('#month, #year').on('change', onPeriodChange);
  $('#page-size').on('change', function () {
    state.pageSize = Number(this.value);
    state.page = 1;
    loadRun();
  });
  $('#prev-page').on('click', () => { state.page -= 1; loadRun(); });
  $('#next-page').on('click', () => { state.page += 1; loadRun(); });
  $('#retry-button').on('click', loadRun);
  $('#alert-close').on('click', hideAlert);

  // Running payroll can't be undone, so always ask for confirmation first.
  $('#run-button').on('click', () => {
    $('#confirm-period').text(period(state.month, state.year));
    dialog.returnValue = '';
    dialog.showModal();
  });
  $(dialog).on('close', () => {
    if (dialog.returnValue === 'confirm') runPayroll();
  });

  loadRun();

  // ---- API calls -------------------------------------------------------------

  function onPeriodChange() {
    state.month = Number($('#month').val());
    state.year = Number($('#year').val());
    state.page = 1;
    hideAlert();
    // Keep the month in the URL, so a refresh or shared link shows the same month.
    history.replaceState(null, '', `?month=${state.month}&year=${state.year}`);
    loadRun();
  }

  /** GET /api/payroll/{month}/{year}. A 404 simply means "not run yet". */
  function loadRun() {
    // Cancel the previous request. If HR clicks through months quickly, a slow
    // older response must never overwrite the month they are looking at now.
    if (activeLoad) activeLoad.abort();
    setLoading(true);

    const request = $.ajax({
      url: `/api/payroll/${state.month}/${state.year}`,
      data: { page: state.page, pageSize: state.pageSize },
      dataType: 'json',
    });
    activeLoad = request;

    request
      .done(renderRun)
      .fail((xhr, textStatus) => {
        if (textStatus === 'abort') return; // replaced by a newer request
        if (xhr.status === 404) {
          renderNotRun();
        } else {
          const error = readError(xhr);
          renderLoadFailed();
          showAlert('error', error.title, error.detail);
        }
      })
      .always(() => {
        // Only the latest request may end the loading state.
        if (activeLoad === request) {
          activeLoad = null;
          setLoading(false);
        }
      });
  }

  /** POST /api/payroll/run, then show the saved result. */
  function runPayroll() {
    const { month, year } = state;
    state.running = true;
    hideAlert();
    updateControls();

    $.ajax({
      url: '/api/payroll/run',
      method: 'POST',
      contentType: 'application/json',
      data: JSON.stringify({ month, year }),
      dataType: 'json',
    })
      .done((summary) => {
        showAlert('success', 'Payroll finalised.',
          `${period(month, year)}: ${summary.EmployeeCount} employees, total net pay ${money(summary.TotalNetPay)}.`);
      })
      .fail((xhr) => {
        // 409 = already exists (e.g. a colleague ran it a moment ago).
        // 422 = data not ready (missing attendance) - the message names who is missing.
        const error = readError(xhr);
        showAlert(xhr.status === 409 ? 'info' : 'error', error.title, error.detail);
      })
      .always(() => {
        state.running = false;
        state.page = 1;
        loadRun(); // show the saved run (or "not run yet")
      });
  }

  /**
   * Turns a failed AJAX call into { title, detail }. Every error from our API is
   * ProblemDetails JSON ({ title, detail, errors }), so this is the only place
   * that needs to know that shape.
   */
  function readError(xhr) {
    if (xhr.status === 0) {
      return { title: 'Cannot reach the server', detail: 'Check that the API is running, then try again.' };
    }
    const problem = xhr.responseJSON || {};
    // Model-validation errors (400 from [ApiController]) put messages in `errors`.
    const firstValidationMessage = Object.values(problem.errors || {}).flat()[0];
    return {
      title: problem.title || `Request failed (${xhr.status})`,
      detail: problem.detail || firstValidationMessage || 'Something went wrong. Please try again.',
    };
  }

  // ---- Rendering -------------------------------------------------------------
  // .text() is used for every value from the server (never .html()), so data
  // can't inject HTML or script into the page.

  function renderRun(data) {
    const summary = data.Summary;
    const lines = data.Lines;
    state.runExists = true;
    $('#empty').prop('hidden', true);
    $('#run-view').prop('hidden', false);

    $('#run-period').text(period(summary.Month, summary.Year));
    $('#run-meta').text(`Run #${summary.PayrollRunId} · finalised ${dateTime(summary.FinalisedAt)}`);

    // Totals come from the server and cover ALL employees, not just this page.
    $('#stat-employees').text(summary.EmployeeCount);
    $('#stat-gross').text(money(summary.TotalGrossPay));
    $('#stat-pf').text(money(summary.TotalPFDeduction));
    $('#stat-net').text(money(summary.TotalNetPay));

    $('#payroll-rows').empty().append(lines.Items.map((line) => buildRow(line, summary.PayrollRunId)));

    $('#totals-label').text(`Total · all ${summary.EmployeeCount} employees`);
    $('#total-gross').text(money(summary.TotalGrossPay));
    $('#total-pf').text(money(summary.TotalPFDeduction));
    $('#total-pt').text(money(summary.TotalProfessionalTax));
    $('#total-net').text(money(summary.TotalNetPay));

    const first = (lines.PageNumber - 1) * lines.PageSize + 1;
    const last = first + lines.Items.length - 1;
    $('#page-info').text(lines.Items.length
      ? `Showing ${first}–${last} of ${lines.TotalCount} · Page ${lines.PageNumber} of ${lines.TotalPages}`
      : 'No employees on this page');
    $('#prev-page').prop('disabled', lines.PageNumber <= 1);
    $('#next-page').prop('disabled', lines.PageNumber >= lines.TotalPages);
  }

  function buildRow(line, payrollRunId) {
    const $employee = $('<td>').append(
      $('<div class="employee__name">').text(line.Name),
      $('<div class="employee__meta">').text(`${line.EmployeeCode} · ${line.DepartmentName}`));
    // e.g. "Deductions exceed gross pay; net pay set to 0" - visible, not hidden in a tooltip.
    if (line.Remarks) $employee.append($('<div class="remark">').text(`⚠ ${line.Remarks}`));

    // The payslip is an MVC page rendered by HomeController.Payslip.
    const $payslipLink = $('<a class="link" target="_blank" rel="noopener">')
      .attr('href', `/payslip/${payrollRunId}/${line.EmployeeId}`)
      .attr('aria-label', `Payslip for ${line.Name}`)
      .text('Payslip');

    return $('<tr>').toggleClass('row--flagged', Boolean(line.Remarks)).append(
      $employee,
      numberCell(money(line.BasicSalary)),
      numberCell(line.WorkingDays),
      numberCell(line.DaysPresent),
      numberCell(money(line.GrossPay)),
      numberCell(money(line.PFDeduction)),
      numberCell(money(line.ProfessionalTax)),
      numberCell(money(line.NetPay)).addClass('num--strong'),
      $('<td class="actions">').append($payslipLink));
  }

  function numberCell(value) {
    return $('<td class="num">').text(value);
  }

  function renderNotRun() {
    state.runExists = false;
    $('#run-view').prop('hidden', true);
    $('#empty').prop('hidden', false);
    $('#retry-button').prop('hidden', true);
    $('#empty-title').text(`Payroll hasn't been run for ${period(state.month, state.year)}`);
    $('#empty-text').text('Run payroll to calculate salaries from attendance. The run is finalised straight away and can’t be changed afterwards.');
  }

  function renderLoadFailed() {
    state.runExists = null; // unknown, so the Run button stays disabled
    $('#run-view').prop('hidden', true);
    $('#empty').prop('hidden', false);
    $('#retry-button').prop('hidden', false);
    $('#empty-title').text('Couldn’t load payroll');
    $('#empty-text').text('Something went wrong while loading this month.');
  }

  // ---- UI state --------------------------------------------------------------

  function setLoading(isLoading) {
    state.loading = isLoading;
    const hasRunOnScreen = !$('#run-view').prop('hidden');
    $('#results').attr('aria-busy', String(isLoading)).toggleClass('is-loading', isLoading);

    // Big spinner only when nothing is on screen; otherwise dim the current table
    // while the next page/month loads, so the layout doesn't jump.
    $('#loading').prop('hidden', !isLoading || hasRunOnScreen);
    if (isLoading && !hasRunOnScreen) $('#empty').prop('hidden', true);
    if (isLoading) $('#prev-page, #next-page').prop('disabled', true);
    updateControls();
  }

  function updateControls() {
    // The server is the real guard (409 Conflict); disabling the button just stops
    // double-clicks and runs for a month that is already finalised.
    $('#run-button').prop('disabled', state.loading || state.running || state.runExists !== false);
    $('#run-spinner').prop('hidden', !state.running);
    $('#run-label').text(state.running ? 'Running…' : state.runExists ? 'Already finalised' : 'Run payroll');
    $('#month, #year').prop('disabled', state.running);
  }

  function showAlert(kind, title, detail) {
    $('#alert')
      .attr('class', `alert alert--${kind}`)
      // role="alert" makes screen readers announce errors immediately.
      .attr('role', kind === 'error' ? 'alert' : 'status')
      .prop('hidden', false);
    $('#alert-title').text(title);
    $('#alert-detail').text(detail || '');
  }

  function hideAlert() {
    $('#alert').prop('hidden', true);
  }
});

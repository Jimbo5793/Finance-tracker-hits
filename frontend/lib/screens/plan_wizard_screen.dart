import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/plan_draft.dart';
import '../data/plan_repository.dart';
import '../data/recurring_repository.dart';
import '../data/wallet_repository.dart';
import '../models/plan.dart';
import '../models/recurring_operation.dart';
import '../models/wallet.dart';
import '../utils/money.dart';
import '../utils/ordinal.dart';
import '../utils/plan_math.dart';
import '../widgets/app_shell.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/form_fields.dart';
import '../widgets/state_panel.dart';
import 'discard_plan_dialog.dart';

/// create: empty plan. copy: filled from the previous month's plan. edit: the saved plan of the month.
enum PlanWizardMode { create, copy, edit }

enum _Load { loading, error, ready }

class PlanWizardScreen extends StatefulWidget {
  final PlanRepository plans;
  final RecurringRepository recurring;
  final WalletRepository wallets;

  /// "yyyy-MM"
  final String month;
  final PlanWizardMode mode;

  const PlanWizardScreen({
    super.key,
    required this.plans,
    required this.recurring,
    required this.wallets,
    required this.month,
    required this.mode,
  });

  @override
  State<PlanWizardScreen> createState() => _PlanWizardScreenState();
}

class _PlanWizardScreenState extends State<PlanWizardScreen> {
  _Load _load = _Load.loading;
  String? _loadMessage;
  PlanDraft? _draft;

  int _step = 0; // 0..3
  final _tried = [false, false, false]; // Continue was pressed on this step
  bool _saving = false;
  String? _saveError;

  Plan? _prev;
  bool _prevDone = false;

  DateTime get _first {
    final p = widget.month.split('-');
    return DateTime(int.parse(p[0]), int.parse(p[1]));
  }

  String get _monthName => DateFormat('MMMM').format(_first);
  String get _monthYear => DateFormat('MMMM yyyy').format(_first);
  DateTime get _prevFirst => DateTime(_first.year, _first.month - 1);
  String get _prevMonth => DateFormat('yyyy-MM').format(_prevFirst);
  String get _prevName => DateFormat('MMMM').format(_prevFirst);

  @override
  void initState() {
    super.initState();
    _init();
  }

  @override
  void dispose() {
    _draft?.dispose();
    super.dispose();
  }

  Future<T> _soft<T>(Future<T> f, T fallback) async {
    try {
      return await f;
    } catch (_) {
      return fallback;
    }
  }

  Future<void> _init() async {
    setState(() {
      _load = _Load.loading;
      _loadMessage = null;
    });
    try {
      final structureF = widget.plans.getPlan(widget.month);
      final recurringF = _soft<List<RecurringOperation>>(
        widget.recurring.getAll(),
        const [],
      );
      final walletsF = _soft<List<Wallet>>(
        widget.wallets.getWallets(),
        const [],
      );
      final structure = await structureF;
      final recurring = await recurringF;
      final wallets = await walletsF;
      final prev = await _loadPrev();
      if (!mounted) return;

      Plan? seed;
      if (widget.mode == PlanWizardMode.edit && structure.hasPlan) {
        seed = structure;
      } else if (widget.mode == PlanWizardMode.copy) {
        seed = prev;
      }

      // Recurring payments that count in the plan. Only the ones in the plan's
      // currency can be compared with a limit or counted as income.
      final currencyOf = {for (final w in wallets) w.id: w.currency};
      final expenseRec = <int, List<RecurringOperation>>{};
      final incomeRec = <int, List<RecurringOperation>>{};
      for (final r in recurring) {
        if (!r.isRunning ||
            !r.countInPlan ||
            r.categoryId == null ||
            currencyOf[r.walletId] != structure.currency) {
          continue;
        }
        (r.isIncome ? incomeRec : expenseRec)
            .putIfAbsent(r.categoryId!, () => [])
            .add(r);
      }

      _draft?.dispose();
      setState(() {
        _draft = PlanDraft(
          structure: structure,
          seed: seed,
          recurring: expenseRec,
          recurringIncome: incomeRec,
          prefillIncome:
              !(widget.mode == PlanWizardMode.edit && structure.hasPlan),
        );
        _load = _Load.ready;
      });
    } on PlanLoadException catch (e) {
      if (!mounted) return;
      setState(() {
        _loadMessage = e.message;
        _load = _Load.error;
      });
    }
  }

  /// The previous month's plan, or null when it has none. Loaded once.
  Future<Plan?> _loadPrev() async {
    if (_prevDone) return _prev;
    try {
      final p = await widget.plans.getPlan(_prevMonth);
      _prev = p.hasPlan ? p : null;
    } catch (_) {
      _prev = null;
    }
    _prevDone = true;
    if (mounted) setState(() {});
    return _prev;
  }

  void _snack(String text) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(text)));
  }

  // ---------- copy from the previous month ----------

  Future<void> _copyIncome() async {
    final prev = await _loadPrev();
    if (!mounted) return;
    if (prev == null) return _snack(AppStrings.planNoPrevious(_prevName));
    final d = _draft!;
    var n = 0;
    for (final p in prev.income) {
      final v = p.expected;
      if (v == null) continue;
      for (final c in d.income) {
        if (c.id != p.categoryId) continue;
        c.included = true;
        c.controller.text = amountText(v);
        n++;
      }
    }
    d.refresh();
    if (n == 0) _snack(AppStrings.planNothingToCopy);
  }

  Future<void> _copyLimits() async {
    final prev = await _loadPrev();
    if (!mounted) return;
    if (prev == null) return _snack(AppStrings.planNoPrevious(_prevName));
    final d = _draft!;
    var n = 0;
    for (final p in prev.expenses) {
      final v = p.planned;
      if (v == null) continue;
      for (final c in d.expenses) {
        if (c.id != p.categoryId) continue;
        c.included = true;
        c.controller.text = amountText(v);
        n++;
      }
    }
    d.refresh();
    if (n == 0) _snack(AppStrings.planNothingToCopy);
  }

  // ---------- navigation ----------

  Future<void> _leave([String? to]) async {
    final d = _draft;
    if (d != null && (_step > 0 || d.hasInput)) {
      final discard = await showDiscardPlanDialog(
        context,
        done: _step,
        monthName: _monthName,
      );
      if (discard != true || !mounted) return;
    }
    if (mounted) context.go(to ?? '/plannings?month=${widget.month}');
  }

  /// Number of things to fix on the spending step.
  List<String> _spendingFixes(PlanDraft d) {
    final parts = <String>[];
    if (d.over > 0) {
      parts.add(AppStrings.planOverBy(formatBalance(d.over), d.currency));
    }
    final below = [
      for (final c in d.limitRows)
        if (amountState(c.controller.text) == AmountState.ok &&
            d.limitError(c) != null)
          c.name,
    ];
    if (below.isNotEmpty)
      parts.add(AppStrings.planBelowRecurring(below.join(', ')));
    if (d.limitRows.any(
      (c) => amountState(c.controller.text) != AmountState.ok,
    )) {
      parts.add(AppStrings.planFillLimits);
    }
    return parts;
  }

  int _fixCount(PlanDraft d) {
    final bad = d.limitRows.where((c) => d.limitError(c) != null).length;
    return bad + (d.over > 0 ? 1 : 0);
  }

  void _next() {
    final d = _draft!;
    setState(() => _tried[_step] = true);
    switch (_step) {
      case 0:
        if (d.incomeRows.any((c) => d.incomeError(c) != null)) return;
      case 1:
        if (d.savingsError != null) return;
      case 2:
        if (_fixCount(d) > 0) return;
    }
    setState(() => _step++);
  }

  Future<void> _save() async {
    if (_saving) return;
    final d = _draft!;
    setState(() {
      _saving = true;
      _saveError = null;
    });
    try {
      await widget.plans.savePlan(
        d.month,
        limits: d.limitsMap,
        expectedIncome: d.incomeMap,
        savingsTarget: d.savingsAmount,
      );
      if (d.savingsAmount == null && d.hadSavingsTarget) {
        await widget.plans.clearSavingsTarget(d.month);
      }
      await widget.plans.confirm(d.month);
      if (!mounted) return;
      context.go('/plannings?month=${d.month}', extra: 'saved');
    } on PlanSaveException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _saveError = e.text ?? AppStrings.planSaveFailed;
      });
    }
  }

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    if (_load == _Load.loading) {
      return const PageBody(
        child: Padding(
          padding: EdgeInsets.symmetric(vertical: 120),
          child: Center(
            child: CircularProgressIndicator(
              strokeWidth: 2,
              color: AppColors.textMuted,
            ),
          ),
        ),
      );
    }
    if (_load == _Load.error) {
      return PageBody(
        child: StatePanel(
          icon: Icons.cloud_off_outlined,
          tileColor: AppColors.errorTile,
          iconColor: AppColors.errorIcon,
          title: AppStrings.planLoadFailed,
          message: _loadMessage ?? AppStrings.errorMessage,
          buttonLabel: AppStrings.retry,
          buttonIcon: Icons.refresh,
          onPressed: _init,
        ),
      );
    }

    final d = _draft!;
    final editing = widget.mode == PlanWizardMode.edit;
    return PageBody(
      child: ListenableBuilder(
        listenable: d,
        builder: (context, _) => Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const SizedBox(height: 16),
            Row(
              children: [
                Expanded(
                  child: Text(
                    editing
                        ? AppStrings.editPlanTitle(_monthName)
                        : AppStrings.createPlan(_monthName),
                    style: const TextStyle(
                      fontSize: 36,
                      fontWeight: FontWeight.w500,
                      color: AppColors.textPrimary,
                    ),
                  ),
                ),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 14,
                    vertical: 8,
                  ),
                  decoration: BoxDecoration(
                    color: AppColors.draftBackground,
                    borderRadius: BorderRadius.circular(999),
                  ),
                  child: Text(
                    editing
                        ? AppStrings.monthEditing(_monthYear)
                        : AppStrings.monthDraft(_monthYear),
                    style: const TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w500,
                      color: AppColors.draftText,
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 24),
            _Stepper(current: _step),
            const SizedBox(height: 24),
            LayoutBuilder(
              builder: (context, box) {
                final card = _card(d);
                final summary = _SummaryPanel(
                  draft: d,
                  subtitle: _step == 2
                      ? AppStrings.planSummaryLive(_monthYear)
                      : null,
                );
                if (box.maxWidth < 900) {
                  return Column(
                    children: [card, const SizedBox(height: 24), summary],
                  );
                }
                return Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(child: card),
                    const SizedBox(width: 24),
                    SizedBox(width: 375, child: summary),
                  ],
                );
              },
            ),
          ],
        ),
      ),
    );
  }

  Widget _card(PlanDraft d) {
    final children = switch (_step) {
      0 => _stepIncome(d),
      1 => _stepSavings(d),
      2 => _stepSpending(d),
      _ => _stepReview(d),
    };
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            AppStrings.stepOf(_step + 1),
            style: const TextStyle(
              fontSize: 12,
              fontWeight: FontWeight.w600,
              letterSpacing: 0.8,
              color: AppColors.income,
            ),
          ),
          const SizedBox(height: 4),
          ...children,
        ],
      ),
    );
  }

  Widget _titleRow(String title, {Widget? action}) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: Text(
            title,
            style: const TextStyle(
              fontSize: 26,
              fontWeight: FontWeight.w500,
              color: AppColors.textPrimary,
            ),
          ),
        ),
        if (action != null) action,
      ],
    );
  }

  Widget _ghost(IconData icon, String label, VoidCallback onPressed) {
    return OutlinedButton.icon(
      onPressed: onPressed,
      icon: Icon(icon, size: 16),
      label: Text(label),
      style: OutlinedButton.styleFrom(
        foregroundColor: AppColors.textPrimary,
        side: const BorderSide(color: AppColors.fieldBorder),
        minimumSize: const Size(0, 40),
        padding: const EdgeInsets.symmetric(horizontal: 16),
        textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w500),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
      ),
    );
  }

  Widget _footer({
    required String leftLabel,
    required VoidCallback? onLeft,
    required String rightLabel,
    required VoidCallback? onRight,
    IconData? rightIcon,
    bool busy = false,
  }) {
    const textStyle = TextStyle(fontSize: 14, fontWeight: FontWeight.w600);
    final shape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(8),
    );
    return Column(
      children: [
        const SizedBox(height: 20),
        const Divider(height: 1, color: AppColors.border),
        const SizedBox(height: 20),
        Row(
          children: [
            OutlinedButton.icon(
              onPressed: onLeft,
              icon: leftLabel == AppStrings.planBack
                  ? const Icon(Icons.arrow_back, size: 16)
                  : const SizedBox.shrink(),
              label: Text(leftLabel),
              style: OutlinedButton.styleFrom(
                foregroundColor: AppColors.textPrimary,
                disabledForegroundColor: AppColors.buttonDisabledText,
                side: const BorderSide(color: AppColors.fieldBorder),
                minimumSize: const Size(0, 46),
                padding: const EdgeInsets.symmetric(horizontal: 22),
                textStyle: textStyle,
                shape: shape,
              ),
            ),
            const Spacer(),
            FilledButton(
              onPressed: onRight,
              style: FilledButton.styleFrom(
                backgroundColor: AppColors.primary,
                foregroundColor: AppColors.onPrimary,
                disabledBackgroundColor: AppColors.buttonDisabled,
                disabledForegroundColor: AppColors.buttonDisabledText,
                minimumSize: const Size(0, 46),
                padding: const EdgeInsets.symmetric(horizontal: 22),
                textStyle: textStyle,
                shape: shape,
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (busy) ...[
                    const SizedBox(
                      width: 16,
                      height: 16,
                      child: CircularProgressIndicator(
                        strokeWidth: 2,
                        color: AppColors.buttonDisabledText,
                      ),
                    ),
                    const SizedBox(width: 8),
                  ],
                  Text(rightLabel),
                  if (rightIcon != null) ...[
                    const SizedBox(width: 8),
                    Icon(rightIcon, size: 16),
                  ],
                ],
              ),
            ),
          ],
        ),
      ],
    );
  }

  // ---------- step 1: expected income (US42) ----------

  List<Widget> _stepIncome(PlanDraft d) {
    final rows = d.incomeRows.toList();
    final errors = _tried[0]
        ? rows.where((c) => d.incomeError(c) != null).length
        : 0;
    return [
      _titleRow(
        AppStrings.planStep1Title,
        action: _ghost(
          Icons.refresh,
          AppStrings.useAmountsFrom(_prevName),
          _copyIncome,
        ),
      ),
      const SizedBox(height: 16),
      if (errors > 0) ...[
        _FixBanner(
          title: AppStrings.planFieldsNeedAttention(errors),
          message: AppStrings.planIncomeFixMessage,
        ),
        const SizedBox(height: 16),
      ],
      for (final c in rows)
        _AmountRow(
          key: ValueKey('income-${c.id}'),
          category: c,
          currency: d.currency,
          recurring: d.recurringIncomeOf(c.id),
          error: _tried[0] ? d.incomeError(c) : null,
          onRemove: () {
            c.included = false;
            d.refresh();
          },
        ),
      const Divider(height: 1, color: AppColors.border),
      _addRow(
        d,
        income: true,
        totalLabel: AppStrings.totalExpectedIncome,
        total: '${formatBalance(d.expected ?? 0)} ${d.currency}',
        totalColor: AppColors.textPrimary,
      ),
      _footer(
        leftLabel: AppStrings.cancel,
        onLeft: _leave,
        rightLabel: AppStrings.planContinue,
        rightIcon: Icons.arrow_forward,
        onRight: _next,
      ),
    ];
  }

  Widget _addRow(
    PlanDraft d, {
    required bool income,
    required String totalLabel,
    required String total,
    required Color totalColor,
  }) {
    final removed = (income ? d.income : d.expenses)
        .where((c) => !c.included)
        .toList();
    return Padding(
      padding: const EdgeInsets.only(top: 14),
      child: Row(
        children: [
          PopupMenuButton<DraftCategory>(
            tooltip: '',
            color: AppColors.surface,
            surfaceTintColor: Colors.transparent,
            onSelected: (c) {
              c.included = true;
              d.refresh();
            },
            itemBuilder: (_) => removed.isEmpty
                ? [
                    const PopupMenuItem<DraftCategory>(
                      enabled: false,
                      child: Text(AppStrings.allCategoriesInPlan),
                    ),
                  ]
                : [
                    for (final c in removed)
                      PopupMenuItem<DraftCategory>(
                        value: c,
                        child: Row(
                          children: [
                            EmojiIcon(emoji: c.icon, size: 18),
                            const SizedBox(width: 10),
                            Text(c.name),
                          ],
                        ),
                      ),
                  ],
            child: Text(
              income
                  ? AppStrings.addIncomeCategory
                  : AppStrings.addExpenseCategory,
              style: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w500,
                color: AppColors.income,
              ),
            ),
          ),
          const Spacer(),
          Text(
            totalLabel,
            style: const TextStyle(
              fontSize: 14,
              color: AppColors.textSecondary,
            ),
          ),
          const SizedBox(width: 10),
          Text(
            total,
            style: TextStyle(
              fontSize: 18,
              fontWeight: FontWeight.w600,
              color: totalColor,
            ),
          ),
        ],
      ),
    );
  }

  // ---------- step 2: savings goal (US50) ----------

  List<Widget> _stepSavings(PlanDraft d) {
    final expected = d.expected ?? 0;
    final error = d.savingsError;
    final prev = _prev;
    final planned = prev?.savingsTarget;
    final saved = prev?.result;

    Widget chip(int pct) {
      final value = r2(expected * pct / 100);
      return OutlinedButton(
        onPressed: expected > 0
            ? () => d.savings.text = amountText(value)
            : null,
        style: OutlinedButton.styleFrom(
          foregroundColor: AppColors.textPrimary,
          side: const BorderSide(color: AppColors.fieldBorder),
          minimumSize: const Size(0, 36),
          padding: const EdgeInsets.symmetric(horizontal: 14),
          textStyle: const TextStyle(fontSize: 13),
          shape: const StadiumBorder(),
        ),
        child: Text('$pct% · ${formatBalance(value)}'),
      );
    }

    return [
      _titleRow(AppStrings.planStep2Title),
      const SizedBox(height: 16),
      const Text(
        AppStrings.planSavingsLabel,
        style: TextStyle(
          fontSize: 14,
          fontWeight: FontWeight.w600,
          color: AppColors.textPrimary,
        ),
      ),
      const SizedBox(height: 8),
      Wrap(
        spacing: 10,
        runSpacing: 10,
        crossAxisAlignment: WrapCrossAlignment.center,
        children: [
          SizedBox(
            width: 230,
            child: AppTextField(
              controller: d.savings,
              hint: AppStrings.planAmountHint,
              hasError: error != null,
              suffixText: d.currency,
              keyboardType: const TextInputType.numberWithOptions(
                decimal: true,
              ),
            ),
          ),
          chip(10),
          chip(20),
          chip(25),
        ],
      ),
      if (error != null)
        Padding(
          padding: const EdgeInsets.only(top: 8),
          child: Text(
            error,
            style: const TextStyle(fontSize: 13, color: AppColors.errorText),
          ),
        ),
      if (planned != null && saved != null) ...[
        const SizedBox(height: 20),
        Container(
          width: double.infinity,
          padding: const EdgeInsets.all(14),
          decoration: BoxDecoration(
            color: AppColors.summaryTile,
            borderRadius: BorderRadius.circular(8),
          ),
          child: Row(
            children: [
              Flexible(
                child: Text(
                  AppStrings.planLastMonthSaved(
                    formatBalance(planned),
                    formatBalance(saved),
                    d.currency,
                  ),
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
              if (saved >= planned) ...[
                const SizedBox(width: 6),
                const EmojiIcon(emoji: '🎉', size: 16),
              ],
            ],
          ),
        ),
      ],
      _footer(
        leftLabel: AppStrings.planBack,
        onLeft: () => setState(() => _step--),
        rightLabel: AppStrings.planContinue,
        rightIcon: Icons.arrow_forward,
        onRight: _next,
      ),
    ];
  }

  // ---------- step 3: spending plan (US01) ----------

  List<Widget> _stepSpending(PlanDraft d) {
    final rows = d.limitRows.toList();
    final fixes = _tried[2] ? _spendingFixes(d) : const <String>[];
    final fixCount = _tried[2] ? _fixCount(d) : 0;
    final over = d.over > 0;

    String fixMessage() {
      if (fixes.length == 1) return '${fixes.first}.';
      return '${fixes.sublist(0, fixes.length - 1).join(', ')}, and ${fixes.last}.';
    }

    final planned = d.planned;
    final available = d.available;
    return [
      _titleRow(
        AppStrings.planStep3Title,
        action: _ghost(
          Icons.refresh,
          AppStrings.copyLimitsFrom(_prevName),
          _copyLimits,
        ),
      ),
      const SizedBox(height: 16),
      if (fixCount > 0 && fixes.isNotEmpty) ...[
        _FixBanner(
          title: AppStrings.planNeedsFixes(fixCount),
          message: fixMessage(),
        ),
        const SizedBox(height: 16),
      ],
      if (d.recurringCount > 0) ...[
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
          decoration: BoxDecoration(
            color: AppColors.successBanner,
            borderRadius: BorderRadius.circular(8),
          ),
          child: Row(
            children: [
              const Icon(Icons.repeat, size: 16, color: AppColors.textPrimary),
              const SizedBox(width: 10),
              Expanded(
                child: Text(
                  AppStrings.planRecurringCounted(d.recurringCount),
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              TextButton(
                onPressed: () => _leave('/plannings?tab=recurring'),
                style: TextButton.styleFrom(foregroundColor: AppColors.income),
                child: const Text(AppStrings.planManage),
              ),
            ],
          ),
        ),
        const SizedBox(height: 4),
      ],
      for (final c in rows)
        _AmountRow(
          key: ValueKey('limit-${c.id}'),
          category: c,
          currency: d.currency,
          recurring: d.recurringOf(c.id),
          error: _tried[2] ? d.limitError(c) : null,
          onRemove: () {
            c.included = false;
            d.refresh();
          },
        ),
      const Divider(height: 1, color: AppColors.border),
      _addRow(
        d,
        income: false,
        totalLabel: AppStrings.totalPlanned,
        total: available == null
            ? '${formatBalance(planned ?? 0)} ${d.currency}'
            : '${formatBalance(planned ?? 0)} / ${formatBalance(available)} ${d.currency}',
        totalColor: over ? AppColors.expense : AppColors.income,
      ),
      _footer(
        leftLabel: AppStrings.planBack,
        onLeft: () => setState(() => _step--),
        rightLabel: AppStrings.planContinueReview,
        rightIcon: Icons.arrow_forward,
        onRight: _next,
      ),
    ];
  }

  // ---------- step 4: review ----------

  Widget _section(String title, int step, List<Widget> body) {
    return Container(
      width: double.infinity,
      margin: const EdgeInsets.only(bottom: 16),
      padding: const EdgeInsets.all(18),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  title,
                  style: const TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              TextButton.icon(
                onPressed: _saving ? null : () => setState(() => _step = step),
                icon: const Icon(Icons.edit_outlined, size: 14),
                label: const Text(AppStrings.reviewEdit),
                style: TextButton.styleFrom(foregroundColor: AppColors.income),
              ),
            ],
          ),
          const SizedBox(height: 4),
          ...body,
        ],
      ),
    );
  }

  Widget _reviewLine(Widget label, double amount, {bool bold = false}) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 5),
      child: Row(
        children: [
          Expanded(child: label),
          Text(
            formatBalance(amount),
            style: TextStyle(
              fontSize: 14,
              fontWeight: bold ? FontWeight.w600 : FontWeight.w400,
              color: AppColors.textPrimary,
            ),
          ),
        ],
      ),
    );
  }

  Widget _reviewTotal(String amount, Color color) {
    return Column(
      children: [
        const SizedBox(height: 6),
        const Divider(height: 1, color: AppColors.border),
        const SizedBox(height: 10),
        Row(
          children: [
            const Expanded(
              child: Text(
                AppStrings.reviewTotal,
                style: TextStyle(
                  fontSize: 14,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
            ),
            Text(
              amount,
              style: TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w600,
                color: color,
              ),
            ),
          ],
        ),
      ],
    );
  }

  Widget _nameLabel(DraftCategory c, {bool repeat = false}) {
    return Row(
      children: [
        EmojiIcon(emoji: c.icon, size: 16),
        const SizedBox(width: 8),
        Flexible(
          child: Text(
            c.name,
            overflow: TextOverflow.ellipsis,
            style: const TextStyle(
              fontSize: 14,
              color: AppColors.textSecondary,
            ),
          ),
        ),
        if (repeat) ...[
          const SizedBox(width: 6),
          const Icon(Icons.repeat, size: 13, color: AppColors.income),
        ],
      ],
    );
  }

  List<Widget> _stepReview(PlanDraft d) {
    final income = d.incomeRows.toList();
    final limits = d.limitRows.toList();
    final half = (limits.length / 2).ceil();
    final left = limits.take(half).toList();
    final right = limits.skip(half).toList();
    final goal = d.savingsAmount;

    Widget limitColumn(List<DraftCategory> list) => Expanded(
      child: Column(
        children: [
          for (final c in list)
            _reviewLine(
              _nameLabel(c, repeat: d.recurringOf(c.id).isNotEmpty),
              parseAmount(c.controller.text) ?? 0,
            ),
        ],
      ),
    );

    return [
      _titleRow(AppStrings.planStep4Title),
      const SizedBox(height: 16),
      _section(AppStrings.stepIncome, 0, [
        for (final c in income)
          _reviewLine(_nameLabel(c), parseAmount(c.controller.text) ?? 0),
        _reviewTotal(
          '${formatBalance(d.expected ?? 0)} ${d.currency}',
          AppColors.income,
        ),
      ]),
      _section(AppStrings.stepSavings, 1, [
        if (goal == null)
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 5),
            child: Text(
              AppStrings.reviewNoGoal,
              style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
            ),
          )
        else
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 5),
            child: Row(
              children: [
                const Expanded(
                  child: Text(
                    AppStrings.reviewGoalRow,
                    style: TextStyle(
                      fontSize: 14,
                      fontWeight: FontWeight.w600,
                      color: AppColors.textPrimary,
                    ),
                  ),
                ),
                Text(
                  '${formatBalance(goal)} ${d.currency}',
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ],
            ),
          ),
      ]),
      _section(AppStrings.stepSpending, 2, [
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            limitColumn(left),
            const SizedBox(width: 28),
            limitColumn(right),
          ],
        ),
        _reviewTotal(
          '${formatBalance(d.planned ?? 0)} ${d.currency}',
          AppColors.textPrimary,
        ),
      ]),
      if (_saveError != null) ...[
        _FixBanner(title: AppStrings.planSaveFailed, message: _saveError!),
        const SizedBox(height: 4),
      ],
      _footer(
        leftLabel: AppStrings.planBack,
        onLeft: _saving ? null : () => setState(() => _step--),
        rightLabel: _saving
            ? AppStrings.planSaving
            : (_saveError != null
                  ? AppStrings.tryAgain
                  : AppStrings.planConfirmSave),
        rightIcon: _saving
            ? null
            : (_saveError != null ? Icons.refresh : Icons.check),
        busy: _saving,
        onRight: _saving ? null : _save,
      ),
    ];
  }
}

// ======================= small widgets =======================

class _Stepper extends StatelessWidget {
  final int current;
  const _Stepper({required this.current});

  static const _names = [
    AppStrings.stepIncome,
    AppStrings.stepSavings,
    AppStrings.stepSpending,
    AppStrings.stepReview,
  ];

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 18),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppColors.border),
      ),
      child: Row(
        children: [
          for (var i = 0; i < 4; i++) ...[
            _item(i),
            if (i < 3)
              Expanded(
                child: Container(
                  height: 2,
                  margin: const EdgeInsets.symmetric(horizontal: 12),
                  color: i < current ? AppColors.income : AppColors.border,
                ),
              ),
          ],
        ],
      ),
    );
  }

  Widget _item(int i) {
    final done = i < current;
    final active = i == current;
    final circle = Container(
      width: 32,
      height: 32,
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: done
            ? AppColors.income
            : (active ? AppColors.primary : AppColors.surface),
        shape: BoxShape.circle,
        border: Border.all(
          color: done || active ? Colors.transparent : AppColors.fieldBorder,
        ),
      ),
      child: done
          ? const Icon(Icons.check, size: 16, color: AppColors.onPrimary)
          : Text(
              '${i + 1}',
              style: TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w600,
                color: active ? AppColors.onPrimary : AppColors.textSecondary,
              ),
            ),
    );
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        circle,
        const SizedBox(width: 10),
        Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              done
                  ? AppStrings.stepCompleted
                  : (active
                        ? AppStrings.stepInProgress(i + 1)
                        : AppStrings.stepN(i + 1)),
              style: TextStyle(
                fontSize: 11.5,
                color: done ? AppColors.income : AppColors.textMuted,
              ),
            ),
            Text(
              _names[i],
              style: TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w600,
                color: done || active
                    ? AppColors.textPrimary
                    : AppColors.textSecondary,
              ),
            ),
          ],
        ),
      ],
    );
  }
}

class _FixBanner extends StatelessWidget {
  final String title;
  final String message;
  const _FixBanner({required this.title, required this.message});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: AppColors.errorBannerBackground,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: AppColors.errorBorder),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Icon(Icons.error_outline, size: 18, color: AppColors.errorText),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  title,
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w600,
                    color: AppColors.errorText,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  message,
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.errorText,
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// One category line: chip (and recurring chips), amount field, × to remove, error under it.
class _AmountRow extends StatelessWidget {
  final DraftCategory category;
  final String currency;
  final List<RecurringOperation> recurring;
  final String? error;
  final VoidCallback onRemove;

  const _AmountRow({
    super.key,
    required this.category,
    required this.currency,
    this.recurring = const [],
    this.error,
    required this.onRemove,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 12),
      decoration: const BoxDecoration(
        border: Border(top: BorderSide(color: AppColors.border)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          Row(
            children: [
              Expanded(
                child: Wrap(
                  spacing: 8,
                  runSpacing: 6,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 10,
                        vertical: 5,
                      ),
                      decoration: BoxDecoration(
                        color: AppColors.chipBackground,
                        borderRadius: BorderRadius.circular(999),
                      ),
                      child: Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          EmojiIcon(emoji: category.icon, size: 14),
                          const SizedBox(width: 6),
                          Text(
                            category.name,
                            style: const TextStyle(
                              fontSize: 13.5,
                              color: AppColors.textPrimary,
                            ),
                          ),
                        ],
                      ),
                    ),
                    for (final r in recurring)
                      Container(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 8,
                          vertical: 3,
                        ),
                        decoration: BoxDecoration(
                          color: AppColors.successBanner,
                          borderRadius: BorderRadius.circular(999),
                        ),
                        child: Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            const Icon(
                              Icons.repeat,
                              size: 12,
                              color: AppColors.income,
                            ),
                            const SizedBox(width: 4),
                            Text(
                              '${r.title} ${formatBalance(r.amount)} · ${ordinal(r.day)}',
                              style: const TextStyle(
                                fontSize: 11.5,
                                color: AppColors.income,
                              ),
                            ),
                          ],
                        ),
                      ),
                  ],
                ),
              ),
              const SizedBox(width: 12),
              SizedBox(
                width: 168,
                child: AppTextField(
                  controller: category.controller,
                  hint: AppStrings.planAmountHint,
                  hasError: error != null,
                  suffixText: currency,
                  keyboardType: const TextInputType.numberWithOptions(
                    decimal: true,
                  ),
                ),
              ),
              IconButton(
                onPressed: onRemove,
                icon: const Icon(Icons.close, size: 16),
                color: AppColors.textMuted,
              ),
            ],
          ),
          if (error != null)
            Padding(
              padding: const EdgeInsets.only(top: 6, right: 48),
              child: Text(
                error!,
                textAlign: TextAlign.right,
                style: const TextStyle(
                  fontSize: 12.5,
                  color: AppColors.errorText,
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _SummaryPanel extends StatelessWidget {
  final PlanDraft draft;
  final String? subtitle;
  const _SummaryPanel({required this.draft, this.subtitle});

  @override
  Widget build(BuildContext context) {
    final e = draft.expected;
    final s = draft.savingsAmount;
    final a = draft.available;
    final p = draft.planned;
    final l = draft.left;
    final cur = draft.currency;
    String money(double? v) => v == null ? '—' : formatBalance(v);

    Widget line(String label, String value, {Color? color, bool bold = false}) {
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: 5),
        child: Row(
          children: [
            Expanded(
              child: Text(
                label,
                style: TextStyle(
                  fontSize: 14,
                  fontWeight: bold ? FontWeight.w600 : FontWeight.w400,
                  color: bold ? AppColors.textPrimary : AppColors.textSecondary,
                ),
              ),
            ),
            Text(
              value,
              style: TextStyle(
                fontSize: 14,
                fontWeight: bold ? FontWeight.w600 : FontWeight.w400,
                color: color ?? AppColors.textPrimary,
              ),
            ),
          ],
        ),
      );
    }

    // The bar only makes sense with an income and a goal that fits in it.
    Widget? bar;
    if (e != null && e > 0 && s != null && a != null && a >= 0) {
      final savings = s / e;
      final spending = (p == null ? 0.0 : (p < a ? p : a)) / e;
      final over = draft.over / e;
      final rest = ((a - (p ?? 0)) > 0 ? (a - (p ?? 0)) : 0) / e;
      final parts = <(double, Color, String)>[
        (
          savings,
          AppColors.primary,
          AppStrings.sumSavingsPct((savings * 100).round()),
        ),
        (
          spending,
          AppColors.planSpending,
          AppStrings.sumSpendingPct((spending * 100).round()),
        ),
        (over, AppColors.expense, AppStrings.sumOverPct((over * 100).round())),
        (
          rest,
          AppColors.planRemaining,
          AppStrings.sumNotPlannedPct((rest * 100).round()),
        ),
      ].where((x) => (x.$1 * 1000).round() > 0).toList();
      bar = Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const SizedBox(height: 12),
          ClipRRect(
            borderRadius: BorderRadius.circular(4),
            child: Row(
              children: [
                for (final x in parts)
                  Expanded(
                    flex: (x.$1 * 1000).round(),
                    child: Container(height: 8, color: x.$2),
                  ),
              ],
            ),
          ),
          const SizedBox(height: 10),
          Wrap(
            spacing: 14,
            runSpacing: 4,
            children: [
              for (final x in parts)
                Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Container(
                      width: 8,
                      height: 8,
                      decoration: BoxDecoration(
                        color: x.$2,
                        shape: BoxShape.circle,
                      ),
                    ),
                    const SizedBox(width: 5),
                    Text(
                      x.$3,
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
            ],
          ),
        ],
      );
    }

    return Container(
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            AppStrings.planSummary,
            style: TextStyle(
              fontSize: 20,
              fontWeight: FontWeight.w600,
              color: AppColors.textPrimary,
            ),
          ),
          if (subtitle != null)
            Padding(
              padding: const EdgeInsets.only(top: 2),
              child: Text(
                subtitle!,
                style: const TextStyle(
                  fontSize: 12.5,
                  color: AppColors.textSecondary,
                ),
              ),
            ),
          const SizedBox(height: 10),
          line(AppStrings.sumExpectedIncome, money(e), color: AppColors.income),
          line(
            AppStrings.sumSavingsGoal,
            money(s),
            color: draft.savingsError != null ? AppColors.expense : null,
          ),
          const Divider(height: 20, color: AppColors.border),
          line(
            AppStrings.sumAvailable,
            money(a),
            bold: true,
            color: (a != null && a < 0) ? AppColors.expense : null,
          ),
          line(
            AppStrings.sumPlanned,
            money(p),
            color: draft.over > 0 ? AppColors.expense : null,
          ),
          const Divider(height: 20, color: AppColors.border),
          Row(
            children: [
              const Expanded(
                child: Text(
                  AppStrings.sumLeft,
                  style: TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              Text(
                l == null ? '—' : '${formatBalance(l)} $cur',
                style: TextStyle(
                  fontSize: 24,
                  fontWeight: FontWeight.w600,
                  color: l == null
                      ? AppColors.textMuted
                      : (l < 0 ? AppColors.expense : AppColors.income),
                ),
              ),
            ],
          ),
          ?bar,
        ],
      ),
    );
  }
}

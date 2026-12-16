import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/plan_repository.dart';
import '../models/plan.dart';
import '../widgets/app_shell.dart';
import '../widgets/plan_month_row.dart';
import '../widgets/state_panel.dart';

enum _Status { loading, error, ready }

/// Every month that has a plan, newest first.
class PlanMonthsScreen extends StatefulWidget {
  final PlanRepository plans;
  const PlanMonthsScreen({super.key, required this.plans});

  @override
  State<PlanMonthsScreen> createState() => _PlanMonthsScreenState();
}

class _PlanMonthsScreenState extends State<PlanMonthsScreen> {
  _Status _status = _Status.loading;
  String? _message;
  List<(String, Plan)> _rows = const [];
  late final String _current;

  @override
  void initState() {
    super.initState();
    // The backend counts months in UTC.
    _current = DateFormat('yyyy-MM').format(DateTime.now().toUtc());
    _load();
  }

  Future<Plan?> _one(String month) async {
    try {
      return await widget.plans.getPlan(month);
    } catch (_) {
      return null;
    }
  }

  Future<void> _load() async {
    setState(() {
      _status = _Status.loading;
      _message = null;
    });
    try {
      final list = await widget.plans.getPlans();
      final months = [for (final p in list) p.month];
      final plans = await Future.wait([for (final m in months) _one(m)]);
      final rows = <(String, Plan)>[
        for (var i = 0; i < months.length; i++)
          if (plans[i] != null) (months[i], plans[i]!),
      ];
      if (!mounted) return;
      // Plans exist but none could be read (for example no exchange rate).
      if (rows.isEmpty && months.isNotEmpty) {
        setState(() => _status = _Status.error);
        return;
      }
      setState(() {
        _rows = rows;
        _status = _Status.ready;
      });
    } on PlanLoadException catch (e) {
      if (!mounted) return;
      setState(() {
        _message = e.message;
        _status = _Status.error;
      });
    }
  }

  PlanMonthKind _kind(String month) {
    final c = month.compareTo(_current);
    return c == 0
        ? PlanMonthKind.current
        : (c > 0 ? PlanMonthKind.upcoming : PlanMonthKind.past);
  }

  @override
  Widget build(BuildContext context) {
    return PageBody(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const SizedBox(height: 16),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      AppStrings.planningsTitle,
                      style: TextStyle(
                        fontSize: 36,
                        fontWeight: FontWeight.w500,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    SizedBox(height: 6),
                    Text(
                      AppStrings.allPlansSubtitle,
                      style: TextStyle(fontSize: 15, color: AppColors.textSecondary),
                    ),
                  ],
                ),
              ),
              OutlinedButton.icon(
                onPressed: () => context.go('/plannings'),
                icon: const Icon(Icons.arrow_back, size: 16),
                label: const Text(AppStrings.backToPlan),
                style: OutlinedButton.styleFrom(
                  foregroundColor: AppColors.textPrimary,
                  side: const BorderSide(color: AppColors.fieldBorder),
                  minimumSize: const Size(0, 44),
                  padding: const EdgeInsets.symmetric(horizontal: 18),
                  textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w500),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(8),
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 32),
          _body(),
        ],
      ),
    );
  }

  Widget _body() {
    switch (_status) {
      case _Status.loading:
        return const Padding(
          padding: EdgeInsets.symmetric(vertical: 72),
          child: Center(
            child: CircularProgressIndicator(
              strokeWidth: 2,
              color: AppColors.textMuted,
            ),
          ),
        );
      case _Status.error:
        return StatePanel(
          icon: Icons.cloud_off_outlined,
          tileColor: AppColors.errorTile,
          iconColor: AppColors.errorIcon,
          title: AppStrings.planLoadFailed,
          message: _message ?? AppStrings.errorMessage,
          buttonLabel: AppStrings.retry,
          buttonIcon: Icons.refresh,
          onPressed: _load,
        );
      case _Status.ready:
        if (_rows.isEmpty) {
          return StatePanel(
            icon: Icons.edit_calendar_outlined,
            tileColor: AppColors.iconTile,
            iconColor: AppColors.iconTileIcon,
            title: AppStrings.noPlansTitle,
            message: AppStrings.noPlansMessage,
            buttonLabel: AppStrings.goToMonthlyPlan,
            buttonIcon: Icons.arrow_back,
            onPressed: () => context.go('/plannings'),
          );
        }
        return Container(
          width: double.infinity,
          clipBehavior: Clip.antiAlias,
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: AppColors.border),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Padding(
                padding: EdgeInsets.all(24),
                child: Text(
                  AppStrings.allPlansTitle,
                  style: TextStyle(
                    fontSize: 20,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              for (final (month, plan) in _rows) ...[
                const Divider(height: 1, color: AppColors.border),
                PlanMonthRow(
                  month: month,
                  plan: plan,
                  kind: _kind(month),
                  onView: () => context.go('/plannings?month=$month'),
                ),
              ],
            ],
          ),
        );
    }
  }
}
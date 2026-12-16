import 'dart:async';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import 'data/auth_repository.dart';
import 'data/auth_session.dart';
import 'data/category_repository.dart';
import 'data/operation_repository.dart';
import 'data/wallet_repository.dart';
import 'data/settings_repository.dart';
import 'data/statistics_repository.dart';
import 'data/rate_history_repository.dart';
import 'models/wallet.dart';
import 'screens/statistics_screen.dart';
import 'screens/login_screen.dart';
import 'screens/wallet_details_screen.dart';
import 'screens/wallets_screen.dart';
import 'screens/categories_screen.dart';
import 'screens/settings_screen.dart';
import 'screens/signup_screen.dart';
import 'screens/forgot_password_screen.dart';
import 'screens/currency_history_screen.dart';
import 'widgets/app_shell.dart';
import 'data/recurring_repository.dart';
import 'screens/plannings_screen.dart';
import 'package:intl/intl.dart';
import 'data/plan_repository.dart';
import 'screens/plan_wizard_screen.dart';
import 'screens/plan_months_screen.dart';

String? _validMonth(String? s) =>
    (s != null && RegExp(r'^\d{4}-(0[1-9]|1[0-2])$').hasMatch(s)) ? s : null;

GoRouter buildRouter({
  required AuthSession session,
  required AuthRepository auth,
  required WalletRepository wallets,
  required OperationRepository operations,
  required CategoryRepository categories,
  required GlobalKey<NavigatorState> navigatorKey,
  required SettingsRepository settings,
  required StatisticsRepository statistics,
  required RateHistoryRepository rateHistory,
  required RecurringRepository recurring,
  required PlanRepository plans,
}) {
  final shell = ShellController();
  Future<void> logOut() async {
    final token = session.token;
    await session.signOut();
    if (token != null) unawaited(auth.logout(token));
  }

  return GoRouter(
    initialLocation: '/wallets',
    // Signing in or out re-runs the redirect below.
    navigatorKey: navigatorKey,
    refreshListenable: session,
    redirect: (context, state) {
      // Pages a visitor without a login may open.
      const publicPaths = {'/login', '/signup', '/forgot-password'};
      final isPublic = publicPaths.contains(state.uri.path);
      if (!session.isLoggedIn) return isPublic ? null : '/login';
      return isPublic ? '/wallets' : null;
    },
    routes: [
      // Outside the shell: no sidebar and no top bar on these screens.
      GoRoute(
        path: '/login',
        pageBuilder: (context, state) => NoTransitionPage(
          child: LoginScreen(
            repository: auth,
            session: session,
            // "/login?registered=1" comes from a verified sign-up.
            showRegistered: state.uri.queryParameters['registered'] == '1',
            showReset: state.uri.queryParameters['reset'] == '1',
          ),
        ),
      ),
      GoRoute(
        path: '/signup',
        pageBuilder: (context, state) =>
            NoTransitionPage(child: SignupScreen(repository: auth)),
      ),
      GoRoute(
        path: '/forgot-password',
        pageBuilder: (context, state) =>
            NoTransitionPage(child: ForgotPasswordScreen(repository: auth)),
      ),
      GoRoute(
        path: '/settings',
        pageBuilder: (context, state) => NoTransitionPage(
          child: SettingsScreen(
            settings: settings,
            wallets: wallets,
            onLogOut: logOut,
          ),
        ),
      ),
      GoRoute(
        path: '/settings/currency-history',
        pageBuilder: (context, state) => NoTransitionPage(
          child: CurrencyHistoryScreen(
            settings: settings,
            wallets: wallets,
            history: rateHistory,
            onLogOut: logOut,
          ),
        ),
      ),
      // Everything inside this route shares one sidebar and one top bar.
      ShellRoute(
        builder: (context, state, child) => AppShell(
          location: state.uri.path,
          controller: shell,
          onLogOut: logOut,
          child: child,
        ),
        routes: [
          GoRoute(
            path: '/wallets',
            pageBuilder: (context, state) => NoTransitionPage(
              child: WalletsScreen(
                repository: wallets,
                operationRepository: operations,
                categoryRepository: categories,
                settings: settings,
              ),
            ),
          ),
          GoRoute(
            path: '/plannings',
            pageBuilder: (context, state) {
              final month = _validMonth(state.uri.queryParameters['month']);
              final tab = state.uri.queryParameters['tab'];
              return NoTransitionPage(
                child: PlanningsScreen(
                  key: ValueKey('${month ?? 'current'}-${tab ?? ''}'),
                  plans: plans,
                  recurring: recurring,
                  wallets: wallets,
                  categories: categories,
                  month: month,
                  openRecurring: tab == 'recurring',
                  openActual: tab == 'actual',
                  justSaved: state.extra == 'saved',
                ),
              );
            },
          ),
          GoRoute(
            path: '/plannings/months',
            pageBuilder: (context, state) =>
                NoTransitionPage(child: PlanMonthsScreen(plans: plans)),
          ),
          GoRoute(
            path: '/plannings/plan',
            pageBuilder: (context, state) {
              final q = state.uri.queryParameters;
              final month =
                  _validMonth(q['month']) ??
                  DateFormat('yyyy-MM').format(DateTime.now().toUtc());
              final mode = switch (q['mode']) {
                'edit' => PlanWizardMode.edit,
                'copy' => PlanWizardMode.copy,
                _ => PlanWizardMode.create,
              };
              return NoTransitionPage(
                child: PlanWizardScreen(
                  key: ValueKey('$month-${mode.name}'),
                  plans: plans,
                  recurring: recurring,
                  wallets: wallets,
                  month: month,
                  mode: mode,
                ),
              );
            },
          ),
          GoRoute(
            path: '/statistics',
            pageBuilder: (context, state) => NoTransitionPage(
              child: StatisticsScreen(
                key: ValueKey(state.uri.queryParameters['month']),
                repository: statistics,
                initialMonth: _validMonth(state.uri.queryParameters['month']),
              ),
            ),
          ),
          GoRoute(
            path: '/wallets/:id',
            redirect: (context, state) =>
                int.tryParse(state.pathParameters['id'] ?? '') == null
                ? '/wallets'
                : null,
            pageBuilder: (context, state) {
              final id = int.parse(state.pathParameters['id']!);
              final extra = state.extra;
              return NoTransitionPage(
                child: WalletDetailsScreen(
                  key: ValueKey(id),
                  walletId: id,
                  // Passed when coming from the list. Lost on a browser reload, so the screen
                  // can also load the wallet by itself.
                  initialWallet: extra is Wallet ? extra : null,
                  walletRepository: wallets,
                  operationRepository: operations,
                  categoryRepository: categories,
                  shell: shell,
                ),
              );
            },
          ),
          GoRoute(
            path: '/wallets/:id/categories',
            redirect: (context, state) =>
                int.tryParse(state.pathParameters['id'] ?? '') == null
                ? '/wallets'
                : null,
            pageBuilder: (context, state) {
              final id = int.parse(state.pathParameters['id']!);
              return NoTransitionPage(
                child: CategoriesScreen(
                  key: ValueKey(id),
                  walletId: id,
                  walletRepository: wallets,
                  categoryRepository: categories,
                  shell: shell,
                ),
              );
            },
          ),
        ],
      ),
    ],
  );
}

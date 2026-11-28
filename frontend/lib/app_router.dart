import 'dart:async';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import 'data/auth_repository.dart';
import 'data/auth_session.dart';
import 'data/category_repository.dart';
import 'data/operation_repository.dart';
import 'data/wallet_repository.dart';
import 'models/wallet.dart';
import 'screens/login_screen.dart';
import 'screens/wallet_details_screen.dart';
import 'screens/wallets_screen.dart';
import 'screens/categories_screen.dart';
import 'widgets/app_shell.dart';

GoRouter buildRouter({
  required AuthSession session,
  required AuthRepository auth,
  required WalletRepository wallets,
  required OperationRepository operations,
  required CategoryRepository categories,
}) {
  final shell = ShellController();

  return GoRouter(
    initialLocation: '/wallets',
    // Signing in or out re-runs the redirect below.
    refreshListenable: session,
    redirect: (context, state) {
      final atLogin = state.uri.path == '/login';
      if (!session.isLoggedIn) return atLogin ? null : '/login';
      return atLogin ? '/wallets' : null;
    },
    routes: [
      // Outside the shell: no sidebar and no top bar on the login screen.
      GoRoute(
        path: '/login',
        pageBuilder: (context, state) => NoTransitionPage(
          child: LoginScreen(repository: auth, session: session),
        ),
      ),
      // Everything inside this route shares one sidebar and one top bar.
      ShellRoute(
        builder: (context, state, child) => AppShell(
          location: state.uri.path,
          controller: shell,
          onLogOut: () async {
            final token = session.token;
            // First, locally: the token leaves the storage and the redirect
            // above opens /login right away, even if the backend is down.
            await session.signOut();
            // Then tell the backend so the token stops working. Best effort,
            // and nobody waits for it.
            if (token != null) unawaited(auth.logout(token));
          },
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

import 'package:flutter/material.dart';

import '../data/category_repository.dart';
import '../data/operation_repository.dart';
import '../data/wallet_repository.dart';
import '../models/operation.dart';
import '../models/wallet.dart';
import 'record_operation_dialog.dart';

/// Opens the transfer form. Completes with the new operation, or null if cancelled.
/// [initialWallet] is the "From" wallet. With [chooseWallet] false it cannot be changed.
Future<Operation?> showRecordTransferDialog(
  BuildContext context, {
  required WalletRepository wallets,
  required CategoryRepository categories,
  required OperationRepository operations,
  Wallet? initialWallet,
  bool chooseWallet = true,
  VoidCallback? onAddWallet,
}) {
  return showRecordOperationDialog(
    context,
    kind: OperationKind.transfer,
    wallets: wallets,
    categories: categories,
    operations: operations,
    initialWallet: initialWallet,
    chooseWallet: chooseWallet,
    onAddWallet: onAddWallet,
  );
}

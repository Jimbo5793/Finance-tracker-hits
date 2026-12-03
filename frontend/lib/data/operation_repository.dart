import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/conversion_preview.dart';
import '../models/operation.dart';
import 'api_errors.dart';

class OperationLoadException implements Exception {
  const OperationLoadException();
}

/// Thrown when an operation could not be recorded. [fieldErrors] is filled when the
/// backend names wrong fields (keys in lower case). Empty means a general failure
/// (no connection, timeout, server error).
class CreateOperationException implements Exception {
  final Map<String, List<String>> fieldErrors;
  const CreateOperationException([this.fieldErrors = const {}]);
}

/// The backend refused the conversion (no rate for a currency, amount too small/large).
/// [message] is the backend's text, ready to show.
class ConversionRateException implements Exception {
  final String message;
  const ConversionRateException(this.message);
}

/// The conversion could not be asked for (no connection, timeout, server error). Retry may work.
class ConversionFailedException implements Exception {
  const ConversionFailedException();
}

class OperationChangeException implements Exception {
  final Map<String, List<String>> fieldErrors;
  final String? message;
  final int? statusCode;
  const OperationChangeException({
    this.fieldErrors = const {},
    this.message,
    this.statusCode,
  });
}

class OperationRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  OperationRepository({
    required this.baseUrl,
    required this.tokenProvider,
    http.Client? client,
  }) : _client = client ?? http.Client();

  static const _timeout = Duration(seconds: 10);

  Future<Map<String, String>> _headers() async {
    final token = await tokenProvider();
    return {
      'Accept': 'application/json',
      if (token != null) 'Authorization': 'Bearer $token',
    };
  }

  /// GET /operations?walletId=...&limit=500 (500 is the backend maximum, the default is 100).
  Future<List<Operation>> getOperations(int walletId) async {
    try {
      final uri = Uri.parse(
        '$baseUrl/operations',
      ).replace(queryParameters: {'walletId': '$walletId', 'limit': '500'});
      final response = await _client
          .get(uri, headers: await _headers())
          .timeout(_timeout);

      if (response.statusCode != 200) throw const OperationLoadException();

      final data = jsonDecode(response.body) as List<dynamic>;
      return data
          .map((e) => Operation.fromJson(e as Map<String, dynamic>))
          .toList();
    } on OperationLoadException {
      rethrow;
    } catch (_) {
      throw const OperationLoadException();
    }
  }

  /// POST /operations. [date] is "yyyy-MM-dd". Returns the new operation,
  /// or throws [CreateOperationException].
  Future<Operation> createOperation({
    required int walletId,
    required String title,
    required double amount,
    required String date,
    String type = 'expense',
    int? categoryId,
    int? subcategoryId,
    String? comment,
  }) async {
    try {
      final response = await _client
          .post(
            Uri.parse('$baseUrl/operations'),
            headers: {...await _headers(), 'Content-Type': 'application/json'},
            body: jsonEncode({
              'walletId': walletId,
              'type': type,
              'title': title,
              'amount':
                  amount, // a JSON number, the backend rejects strings here
              'date': date,
              if (categoryId != null) 'categoryId': categoryId,
              if (subcategoryId != null) 'subcategoryId': subcategoryId,
              if (comment != null) 'comment': comment,
            }),
          )
          .timeout(_timeout);

      if (response.statusCode == 201 || response.statusCode == 200) {
        return Operation.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      }
      if (response.statusCode == 400) {
        throw CreateOperationException(parseFieldErrors(response.body));
      }
      if (response.statusCode == 404) {
        // The wallet is not the user's (or does not exist).
        throw CreateOperationException({
          'walletid': [parseTitle(response.body) ?? 'Wallet not found.'],
        });
      }
      throw const CreateOperationException();
    } on CreateOperationException {
      rethrow;
    } catch (_) {
      throw const CreateOperationException();
    }
  }

  /// POST /operations/transfers. Moves [amount] (in the currency of [walletId])
  /// from [walletId] to [toWalletId]. [date] is "yyyy-MM-dd". Throws
  /// [CreateOperationException]; field keys are lower case ("towalletid", "walletid", ...).
  Future<Operation> createTransfer({
    required int walletId,
    required int toWalletId,
    required String title,
    required double amount,
    required String date,
    String? comment,
  }) async {
    try {
      final response = await _client
          .post(
            Uri.parse('$baseUrl/operations/transfers'),
            headers: {...await _headers(), 'Content-Type': 'application/json'},
            body: jsonEncode({
              'title': title,
              'walletId': walletId,
              'toWalletId': toWalletId,
              'amount': amount,
              'date': date,
              if (comment != null) 'comment': comment,
            }),
          )
          .timeout(_timeout);

      if (response.statusCode == 201 || response.statusCode == 200) {
        return Operation.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      }
      if (response.statusCode == 400) {
        throw CreateOperationException(parseFieldErrors(response.body));
      }
      if (response.statusCode == 404) {
        // One of the wallets is not the user's (or does not exist).
        throw CreateOperationException({
          'walletid': [parseTitle(response.body) ?? 'Wallet not found.'],
        });
      }
      throw const CreateOperationException();
    } on CreateOperationException {
      rethrow;
    } catch (_) {
      throw const CreateOperationException();
    }
  }

  /// PUT /operations/{id}. The backend replaces the whole operation, so anything
  /// left out is cleared: send the old [taxAmount] back, and leave [categoryId] /
  /// [subcategoryId] / [comment] null only when they should be removed.
  /// [mandatory] is for expenses only. [date] is "yyyy-MM-dd".
  Future<Operation> updateOperation({
    required int id,
    required int walletId,
    required String type,
    required String title,
    required double amount,
    required String date,
    int? categoryId,
    int? subcategoryId,
    bool? mandatory,
    double? taxAmount,
    String? comment,
  }) async {
    try {
      final response = await _client
          .put(
            Uri.parse('$baseUrl/operations/$id'),
            headers: {...await _headers(), 'Content-Type': 'application/json'},
            body: jsonEncode({
              'walletId': walletId,
              'type': type,
              'title': title,
              'amount': amount,
              'date': date,
              if (categoryId != null) 'categoryId': categoryId,
              if (subcategoryId != null) 'subcategoryId': subcategoryId,
              if (mandatory != null) 'mandatory': mandatory,
              if (taxAmount != null) 'taxAmount': taxAmount,
              if (comment != null) 'comment': comment,
            }),
          )
          .timeout(_timeout);

      if (response.statusCode == 200) {
        return Operation.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      }
      throw _changeFailure(response);
    } on OperationChangeException {
      rethrow;
    } catch (_) {
      throw const OperationChangeException();
    }
  }

  /// DELETE /operations/{id}. Works for incomes, expenses and transfers of the current month.
  Future<void> deleteOperation(int id) async {
    try {
      final response = await _client
          .delete(
            Uri.parse('$baseUrl/operations/$id'),
            headers: await _headers(),
          )
          .timeout(_timeout);

      if (response.statusCode == 204 || response.statusCode == 200) return;
      throw _changeFailure(response);
    } on OperationChangeException {
      rethrow;
    } catch (_) {
      throw const OperationChangeException();
    }
  }

  OperationChangeException _changeFailure(http.Response response) {
    final code = response.statusCode;
    if (code == 400) {
      return OperationChangeException(
        fieldErrors: parseFieldErrors(response.body),
        statusCode: code,
      );
    }
    if (code == 404 || code == 409) {
      return OperationChangeException(
        message: parseTitle(response.body),
        statusCode: code,
      );
    }
    return OperationChangeException(statusCode: code);
  }

  /// GET /exchange-rates/convert. Throws [ConversionRateException] (the backend says
  /// there is no usable rate) or [ConversionFailedException] (try again).
  Future<ConversionPreview> getConversionPreview({
    required String from,
    required String to,
    required double amount,
  }) async {
    try {
      final uri = Uri.parse('$baseUrl/exchange-rates/convert').replace(
        queryParameters: {
          'from': from,
          'to': to,
          'amount': amount.toStringAsFixed(2),
        },
      );
      final response = await _client
          .get(uri, headers: await _headers())
          .timeout(_timeout);

      if (response.statusCode == 200) {
        return ConversionPreview.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      }
      if (response.statusCode == 400) {
        final errors = parseFieldErrors(response.body);
        final message =
            errors.values.expand((m) => m).firstOrNull ??
            parseTitle(response.body) ??
            'There is no exchange rate for these currencies.';
        throw ConversionRateException(message);
      }
      throw const ConversionFailedException();
    } on ConversionRateException {
      rethrow;
    } catch (_) {
      throw const ConversionFailedException();
    }
  }
}

import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/recurring_operation.dart';
import 'api_errors.dart';

class RecurringLoadException implements Exception {
  const RecurringLoadException();
}

/// Thrown when a schedule could not be created. [fieldErrors] keys are lower case
/// ("title", "amount", "walletid", "day", "startson", "endson", "maxruns", ...).
/// Empty means a general failure (no connection, timeout, server error).
class CreateRecurringException implements Exception {
  final Map<String, List<String>> fieldErrors;
  const CreateRecurringException([this.fieldErrors = const {}]);
}

/// A schedule could not be paused, resumed or deleted.
class RecurringChangeException implements Exception {
  final int? statusCode;
  final String? message;
  const RecurringChangeException({this.statusCode, this.message});
  bool get isNotFound => statusCode == 404;
}

class RecurringRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  RecurringRepository({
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

  /// GET /recurring-operations: every schedule of the user, oldest first.
  Future<List<RecurringOperation>> getAll() async {
    try {
      final response = await _client
          .get(
            Uri.parse('$baseUrl/recurring-operations'),
            headers: await _headers(),
          )
          .timeout(_timeout);
      if (response.statusCode != 200) throw const RecurringLoadException();
      final data = jsonDecode(response.body) as List<dynamic>;
      return data
          .map((e) => RecurringOperation.fromJson(e as Map<String, dynamic>))
          .toList();
    } on RecurringLoadException {
      rethrow;
    } catch (_) {
      throw const RecurringLoadException();
    }
  }

  /// POST /recurring-operations. [startsOn] and [endsOn] are "yyyy-MM-dd".
  /// [endsOn] and [maxRuns] cannot be sent together (the backend refuses it).
  Future<RecurringOperation> create({
    required int walletId,
    required String type,
    required String title,
    required double amount,
    required int day,
    required String startsOn,
    String? endsOn,
    int? maxRuns,
    int? categoryId,
    int? subcategoryId,
    bool countInPlan = true,
  }) async {
    try {
      final response = await _client
          .post(
            Uri.parse('$baseUrl/recurring-operations'),
            headers: {...await _headers(), 'Content-Type': 'application/json'},
            body: jsonEncode({
              'walletId': walletId,
              'type': type,
              'title': title,
              'amount': amount, // a JSON number, the backend rejects strings
              'day': day,
              'startsOn': startsOn,
              if (endsOn != null) 'endsOn': endsOn,
              if (maxRuns != null) 'maxRuns': maxRuns,
              if (categoryId != null) 'categoryId': categoryId,
              if (subcategoryId != null) 'subcategoryId': subcategoryId,
              'countInPlan': countInPlan,
            }),
          )
          .timeout(_timeout);

      if (response.statusCode == 201 || response.statusCode == 200) {
        return RecurringOperation.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      }
      if (response.statusCode == 400) {
        throw CreateRecurringException(parseFieldErrors(response.body));
      }
      if (response.statusCode == 404) {
        throw CreateRecurringException({
          'walletid': [parseTitle(response.body) ?? 'Wallet not found.'],
        });
      }
      throw const CreateRecurringException();
    } on CreateRecurringException {
      rethrow;
    } catch (_) {
      throw const CreateRecurringException();
    }
  }

  /// PUT /recurring-operations/{id}/active. Returns the updated schedule.
  Future<RecurringOperation> setActive(int id, bool active) async {
    try {
      final response = await _client
          .put(
            Uri.parse('$baseUrl/recurring-operations/$id/active'),
            headers: {...await _headers(), 'Content-Type': 'application/json'},
            body: jsonEncode({'active': active}),
          )
          .timeout(_timeout);
      if (response.statusCode == 200) {
        return RecurringOperation.fromJson(
          jsonDecode(response.body) as Map<String, dynamic>,
        );
      }
      throw _failure(response);
    } on RecurringChangeException {
      rethrow;
    } catch (_) {
      throw const RecurringChangeException();
    }
  }

  /// DELETE /recurring-operations/{id}. Operations already recorded stay.
  Future<void> delete(int id) async {
    try {
      final response = await _client
          .delete(
            Uri.parse('$baseUrl/recurring-operations/$id'),
            headers: await _headers(),
          )
          .timeout(_timeout);
      if (response.statusCode == 204 || response.statusCode == 200) return;
      throw _failure(response);
    } on RecurringChangeException {
      rethrow;
    } catch (_) {
      throw const RecurringChangeException();
    }
  }

  RecurringChangeException _failure(http.Response response) {
    final code = response.statusCode;
    return RecurringChangeException(
      statusCode: code,
      message: (code == 404 || code == 409) ? parseTitle(response.body) : null,
    );
  }
}
import 'dart:convert';

import 'package:http/http.dart' as http;

import '../models/plan.dart';
import 'api_errors.dart';

/// A plan could not be loaded. 409 carries the backend's reason in [message]
/// (for example no main currency yet).
class PlanLoadException implements Exception {
  final int? statusCode;
  final String? message;
  const PlanLoadException({this.statusCode, this.message});
}

/// A plan could not be saved or confirmed. [fieldErrors] keys are lower case
/// ("limits[0].amount", "savingstarget", ...).
class PlanSaveException implements Exception {
  final int? statusCode;
  final Map<String, List<String>> fieldErrors;
  final String? message;
  const PlanSaveException({
    this.statusCode,
    this.fieldErrors = const {},
    this.message,
  });

  /// One sentence to show, or null for a general failure.
  String? get text =>
      message ?? fieldErrors.values.expand((m) => m).firstOrNull;
}

class PlanRepository {
  final String baseUrl;
  final Future<String?> Function() tokenProvider;
  final http.Client _client;

  PlanRepository({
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

  /// GET /plans/{month} ("yyyy-MM"). Works for any month, with or without a plan.
  Future<Plan> getPlan(String month) async {
    try {
      final response = await _client
          .get(Uri.parse('$baseUrl/plans/$month'), headers: await _headers())
          .timeout(_timeout);
      if (response.statusCode == 200) {
        return Plan.fromJson(jsonDecode(response.body) as Map<String, dynamic>);
      }
      throw PlanLoadException(
        statusCode: response.statusCode,
        message: response.statusCode == 409 ? parseTitle(response.body) : null,
      );
    } on PlanLoadException {
      rethrow;
    } catch (_) {
      throw const PlanLoadException();
    }
  }

  /// GET /plans: the months that have a plan, newest first.
  Future<List<PlanListItem>> getPlans() async {
    try {
      final response = await _client
          .get(Uri.parse('$baseUrl/plans'), headers: await _headers())
          .timeout(_timeout);
      if (response.statusCode != 200) throw const PlanLoadException();
      return [
        for (final e in jsonDecode(response.body) as List<dynamic>)
          PlanListItem.fromJson(e as Map<String, dynamic>),
      ];
    } on PlanLoadException {
      rethrow;
    } catch (_) {
      throw const PlanLoadException();
    }
  }

  /// PUT /plans/{month}: replaces the limits and the expected incomes with the
  /// maps (category id → amount). A null [savingsTarget] leaves the old one as it is.
  Future<Plan> savePlan(
    String month, {
    required Map<int, double> limits,
    required Map<int, double> expectedIncome,
    double? savingsTarget,
  }) {
    List<Map<String, Object>> items(Map<int, double> m) => [
      for (final e in m.entries) {'categoryId': e.key, 'amount': e.value},
    ];
    return _write('PUT', '/plans/$month', {
      'limits': items(limits),
      'expectedIncome': items(expectedIncome),
      if (savingsTarget != null) 'savingsTarget': savingsTarget,
    });
  }

  /// PUT /plans/{month}/savings-target with null: removes the goal.
  Future<Plan> clearSavingsTarget(String month) =>
      _write('PUT', '/plans/$month/savings-target', {'amount': null});

  /// PUT /plans/{month}/limits/{categoryId}: one limit.
  Future<Plan> setLimit(String month, int categoryId, double amount) =>
      _write('PUT', '/plans/$month/limits/$categoryId', {'amount': amount});

  /// POST /plans/{month}/confirm
  Future<Plan> confirm(String month) =>
      _write('POST', '/plans/$month/confirm', null);

  Future<Plan> _write(String method, String path, Object? body) async {
    try {
      final uri = Uri.parse('$baseUrl$path');
      final headers = {...await _headers(), 'Content-Type': 'application/json'};
      final pending = method == 'PUT'
          ? _client.put(uri, headers: headers, body: jsonEncode(body))
          : _client.post(uri, headers: headers);
      final response = await pending.timeout(_timeout);

      if (response.statusCode == 200 || response.statusCode == 201) {
        return Plan.fromJson(jsonDecode(response.body) as Map<String, dynamic>);
      }
      final code = response.statusCode;
      throw PlanSaveException(
        statusCode: code,
        fieldErrors: code == 400 ? parseFieldErrors(response.body) : const {},
        message: (code == 409 || code == 404)
            ? parseTitle(response.body)
            : null,
      );
    } on PlanSaveException {
      rethrow;
    } catch (_) {
      throw const PlanSaveException();
    }
  }
}

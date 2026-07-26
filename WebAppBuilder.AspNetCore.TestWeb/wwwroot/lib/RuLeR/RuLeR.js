var RuLeR = function (rules, variableProvider, isAsync, timeout, valueFormatter)
{
    this.rs = new RuleState(valueFormatter);
    this._vars = {};
    rules.extend(this);
    this._variableProvider = variableProvider;
    this._isAsync = isAsync;
    this._isFirstCall = true;

    this.run = function (model, errorModel, fieldModel, changedFields, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems)
    {
        for (var propertyName in fieldModel)
        {
            if (Object.hasOwnProperty(propertyName))
                delete fieldModel[propertyName].listChanged;
        }

        this.currentDeferred = $.Deferred();
        try
        {
            this.recursionCounter = 0;
            runRecursive.call(this, model, errorModel, fieldModel, changedFields, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems);
        }
        catch (e)
        {
            this.currentDeferred.reject(e);
        }

        return this.currentDeferred;
    }

    this.cancel = function ()
    {
        if (this.currentAjax)
            this.currentAjax.abort();
    }

    function runRecursive(model, errorModel, fieldModel, changedFields, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems, changedFieldsOfAllRuns)
    {
        if (this.recursionCounter > Math.pow(Object.getOwnPropertyNames(this.functionsToCall).length, 2))
        {
            throw new Error("Infinite recursion detected in rules. Please review and fix. Changed fields in the last iteration: " + JSON.stringify(changedFields));
        }
        this.recursionCounter++;

        if (isAutoCompleteQuery)
        {
            var fieldRule = this.rs.getRule(changedFields[0]);
            if (fieldRule.listVariables)
            {
                for (var i = 0; i < fieldRule.listVariables.length; i++)
                {
                    ModelUtils.setFieldValue(this._vars, fieldRule.listVariables[i]);
                }
            }
        }

        this.refreshVariables(model, isAutoCompleteQuery ? [] : changedFields, this._vars, function ()
        {
            if (changedFields != RuLeR.AllFields)
                this.rs.resetAddedRules();
            else
                this.rs = new RuleState(valueFormatter);

            if (changedFields == RuLeR.AllFields)
                changedFields = [RuLeR.AllFields];

            this.rs.changedFieldsOfCurrentRun = this.changedFieldsOfCurrentRun = new Array();

            var functionsToCall = new Array();
            for (var iChF = 0; iChF < changedFields.length; iChF++)
            {
                var changedField = changedFields[iChF];
                var changedFieldWithoutArrayIndexes = this.removeIndexes(changedField);
                var functionsToCallForChangedField = this.functionsToCall[changedFieldWithoutArrayIndexes];
                if (typeof (functionsToCallForChangedField) != "undefined")
                {
                    var searchForDuplicates = functionsToCall.length > 0;
                    for (var i = 0; i < functionsToCallForChangedField.length; i++)
                    {
                        var found = false;
                        if (searchForDuplicates)
                        {
                            for (var j = 0; !found && j < functionsToCall.length; j++)
                            {
                                found = functionsToCallForChangedField[i] == functionsToCall[j];
                            }
                        }
                        if (!found)
                            functionsToCall.push(functionsToCallForChangedField[i]);
                    }
                }
            }

            if (changedFields.length > 1 || changedFields.length == 1 && changedFields[0] != RuLeR.AllFields)
            {
                for (var i = 0; i < functionsToCall.length; i++)
                {
                    functionsToCall[i].call(this, model, true);
                }
            }

            const oldModel = JSON.parse(JSON.stringify(model));

            for (var i = 0; i < functionsToCall.length; i++)
            {
                functionsToCall[i].call(this, model, false, isAutoCompleteQuery ? [] : changedFields);
            }

            this.rs.apply(model, errorModel, fieldModel, changedFields, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems);

            if (!changedFieldsOfAllRuns)
                changedFieldsOfAllRuns = new Array();
            for (var i = 0; i < changedFields.length; i++)
            {
                if (changedFieldsOfAllRuns.indexOf(changedFields[i]) < 0)
                    changedFieldsOfAllRuns.push(changedFields[i]);
            }

            if (this.changedFieldsOfCurrentRun.length > 0)
            {
                for (var i = 0; i < this.changedFieldsOfCurrentRun.length; i++)
                {
                    const oldValue = ModelUtils.evaluateFieldValue(oldModel, this.changedFieldsOfCurrentRun[i]);
                    const value = ModelUtils.evaluateFieldValue(model, this.changedFieldsOfCurrentRun[i]);

                    if (oldValue == value || JSON.stringify(oldValue) == JSON.stringify(value))
                        this.changedFieldsOfCurrentRun.splice(i--, 1);
                }
            }
            if (this.changedFieldsOfCurrentRun.length > 0)
            {
                runRecursive.call(this, model, errorModel, fieldModel, this.changedFieldsOfCurrentRun, showAllErrors, false, allowInvisibleListItems, changedFieldsOfAllRuns);
            }
            else
            {
                this.rs.changedFieldsOfCurrentRun = new Array();
                this.rs.handleInvalidListItems(model, errorModel, fieldModel, changedFieldsOfAllRuns, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems);
                if (this.rs.changedFieldsOfCurrentRun.length > 0)
                {
                    runRecursive.call(this, model, errorModel, fieldModel, this.rs.changedFieldsOfCurrentRun, showAllErrors, false, allowInvisibleListItems);
                }
                else
                {
                    this.currentDeferred.resolve();
                }
            }
        });
    }

    this.isVariableDefined = isVariableDefined;
    function isVariableDefined(array, indexes)
    {
        if (array && indexes.length > 0)
            return isVariableDefined(array[indexes[0]], indexes.slice(1));

        return hasValue(array);
    }

    this.isVariableValueChanged = function (changedFields, fieldsToCheck)
    {
        if (!changedFields)
            return false;

        for (var i = 0; i < fieldsToCheck.length; i++)
        {
            for (var j = 0; j < changedFields.length; j++)
            {
                if (this.rs.isFieldChanged(fieldsToCheck[i], changedFields[j]))
                    return true;
            }
        }

        return false;
    }

    this.ensureArrays = ensureArrays;
    var arrayConstructor = (new Array).constructor;
    function ensureArrays(array, indexes)
    {
        if (!hasValue(array) || typeof (array.constructor) != "function" || array.constructor != arrayConstructor)
            array = new Array();

        if (indexes.length > 0)
            array[indexes[0]] = ensureArrays(array[indexes[0]], indexes.slice(1));

        return array;
    }

    this.getValueWithErrorHandling = function (variableResult)
    {
        if (variableResult)
        {
            this.rs.removeErrorByVariableId(variableResult.variableId, variableResult.fields);

            if (!variableResult.errorMessage)
                return variableResult.value;

            this.rs.addError({ message: variableResult.errorMessage, variableId: variableResult.variableId, fields: variableResult.fields });
        }
        return null;
    }

    this.enumerateField = enumerateFieldRecursive;
    function enumerateFieldRecursive(model, field)
    {
        var fields = new Array();
        var index = field.indexOf("[]");
        if (index >= 0)
        {
            var enumerable = field.substring(0, index);
            var value = ModelUtils.evaluateFieldValue(model, enumerable);
            if (value && value.length > 0)
            {
                for (var i = 0; i < value.length; i++)
                {
                    var childFields = enumerateFieldRecursive(model, field.replace(enumerable + "[]", enumerable + "[" + i + "]"));
                    for (var j = 0; j < childFields.length; j++)
                        fields.push(childFields[j]);
                }
            }
            else
            {
                fields.push(enumerable);
            }
        }
        else
        {
            fields.push(field);
        }

        return fields;
    }

    this.getVariableValues = function (model, variableQueries, callback)
    {
        if (variableQueries.length > 0)
        {
            var serverSideQueries;
            var originalIndexes;
            var result;

            if (this._isFirstCall)
            {
                this._isFirstCall = false;

                var defaultValues;
                if (typeof (this._variableProvider.GetDefaultVariableValues) == "function")
                    defaultValues = this._variableProvider.GetDefaultVariableValues();

                if (defaultValues)
                {
                    serverSideQueries = new Array();
                    originalIndexes = new Array();
                    result = new Array();

                    for (var i = 0; i < variableQueries.length; i++)
                    {
                        var key = variableQueries[i].Name;
                        if (variableQueries[i].Scope && variableQueries[i].ForEachIndexes)
                        {
                            for (var j = 0; j < variableQueries[i].Scope.length && j < variableQueries[i].ForEachIndexes.length; j++)
                            {
                                key += String.fromCharCode(2) + variableQueries[i].Scope[j] + String.fromCharCode(2) + variableQueries[i].ForEachIndexes[j];
                            }
                        }

                        if (isDefined(defaultValues[key]))
                        {
                            ModelUtils.parseDates(defaultValues[key]);
                            result[i] = defaultValues[key];
                        }
                        else
                        {
                            serverSideQueries.push(variableQueries[i]);
                            originalIndexes.push(i);
                        }
                    }
                }
            }

            if (!serverSideQueries)
            {
                serverSideQueries = variableQueries;
            }

            if (serverSideQueries.length > 0)
            {
                this.currentAjax = $.ajax(
                    {
                        method: "POST",
                        async: this._isAsync ? true : false,
                        url: this._variableProvider.CallbackUrl,
                        contentType: "application/json",
                        timeout: timeout,
                        data: JSON.stringify({ model: model, variableQueries: serverSideQueries })
                    }).done(function (data)
                    {
                        delete this.currentAjax;

                        try
                        {
                            if (isDefined(originalIndexes))
                            {
                                for (var i = 0; i < originalIndexes.length; i++)
                                {
                                    ModelUtils.parseDates(data[i]);
                                    result[originalIndexes[i]] = data[i];
                                }
                            }
                            else
                            {
                                ModelUtils.parseDates(data);
                                result = data;
                            }
                            callback(result);
                        }
                        catch (e)
                        {
                            this.currentDeferred.reject(e);
                        }
                    }.bind(this)).fail(function (error)
                    {
                        delete this.currentAjax;

                        if (error.status === 0 && error.statusText === 'abort')
                            return this.currentDeferred.reject(new AbortException());

                        return this.currentDeferred.reject(error);
                    }.bind(this));
            }
            else
            {
                callback(result);
            }
        }
        else
        {
            callback([]);
        }
    }

    this.rule = function (model, rule)
    {
        const isRecursionLimitApproaching = this.recursionCounter > Math.pow(Object.getOwnPropertyNames(this.functionsToCall).length - 1, 2);
        if (isDefined(rule.valueToSet) && ModelUtils.setFieldValue(model, rule.field, ModelUtils.clone(rule.valueToSet), isRecursionLimitApproaching) && this.changedFieldsOfCurrentRun.indexOf(rule.field) < 0)
        {
            this.changedFieldsOfCurrentRun.push(rule.field);
        }

        this.rs.rule(rule);
    };

    this.resetRules = function (fields)
    {
        for (var i = 0; i < fields.length; i++)
        {
            this.rs.deleteRule(fields[i]);
        }
    };

    this.error = function (error)
    {
        this.rs.addError(error);
    };

    this.resetError = function (errorMessage, fields, variableId)
    {
        this.rs.removeError(errorMessage, fields, variableId);
    };

    this.removeIndexes = this.rs.removeIndexes;

    function isDefined(value)
    {
        return typeof (value) != "undefined";
    }

    function hasValue(value)
    {
        return isDefined(value) && value != null;
    }
};

RuLeR.AllFields = null;

var RuleState = function (valueFormatter)
{
    var rulePropertyNames = ["access", "requiredInitialValue", "requiredError",
        "list", "listVariables", "listNullable", "listItemError", "autoCompleteMinChars",
        "maxLength", "maxLengthError", "minLength", "minLengthError", "decimalScale", "isFixedDecimalFractionalDigits"];

    var _rules = new Object();
    var _rulesAddedFor = new Object();
    var _errors = new Object();

    var _validator = new Validator();

    this.resetAddedRules = function ()
    {
        _rulesAddedFor = new Object();
    };

    this.rule = function (rule)
    {
        if (isDefined(rule.regex) && rule.regexError && rule.regexError.text)
            rule.regexError.text = rule.regexError.text.replace("{PARAM_0}", format(rule.field, rule.regex));
        if (isDefined(rule.maxLength) && rule.maxLengthError && rule.maxLengthError.text)
            rule.maxLengthError.text = rule.maxLengthError.text.replace("{PARAM_0}", format(rule.field,  rule.maxLength));
        if (isDefined(rule.minLength) && rule.minLengthError && rule.minLengthError.text)
            rule.minLengthError.text = rule.minLengthError.text.replace("{PARAM_0}", format(rule.field,  rule.minLength));
        if (rule.rangeError && rule.rangeError.text)
        {
            if (isDefined(rule.minValue) && isDefined(rule.maxValue))
                rule.rangeError.text = rule.rangeError.text.replace("{PARAM_0}", format(rule.field, tryGet(rule, "minValue"))).replace("{PARAM_1}", format(rule.field, tryGet(rule, "maxValue")));
            else if (isDefined(rule.minValue))
                rule.rangeError.text = rule.rangeError.text.replace("{PARAM_0}", format(rule.field, tryGet(rule, "minValue")));
            else if (isDefined(rule.maxValue))
                rule.rangeError.text = rule.rangeError.text.replace("{PARAM_0}", format(rule.field, tryGet(rule, "maxValue")));
        }
        if (isDefined(rule.valueToCompare) && rule.compareError && rule.compareError.text)
            rule.compareError.text = rule.compareError.text.replace("{PARAM_0}", format(rule.field, tryGet(rule, "valueToCompare")));

        functionsToGetters(rule);

        _rulesAddedFor[rule.field] = {};
        if (!isDefined(_rules[rule.field]))
            _rules[rule.field] = mergeRules({ field: rule.field }, rule);
        else
            _rules[rule.field] = mergeRules(_rules[rule.field], rule);

        function tryGet(object, propertyName)
        {
            try
            {
                var value = object[propertyName];
                return typeof value == "function" ? value() : value;
            }
            catch (e)
            {
                return undefined;
            }
        }

        function functionsToGetters(object)
        {
            let ownPropertyNames = Object.getOwnPropertyNames(object);
            for (let i = 0; i < ownPropertyNames.length; i++){
                var propertyName = ownPropertyNames[i];
                if (typeof object[propertyName] == "function")
                    defineProperty(object, propertyName, object[propertyName])
            }

            function defineProperty(object, propertyName, func)
            {
                Object.defineProperty(object, propertyName,
                {
                    get: function()
                    {
                        return func();
                    }
                })
            }
        }
    };

    this.deleteRule = function (field)
    {
        for (var fieldForRule in _rules)
        {
            if (removeIndexes(fieldForRule) == field)
            {
                var rule = _rules[fieldForRule];
                if (hasValue(rule.validationRules))
                {
                    for (var i = 0; i < rule.validationRules.length; i++)
                    {
                        var validationRule = rule.validationRules[i];

                        if (hasValue(validationRule.rangeError))
                            removeError(validationRule.rangeError, concat(concat(field, validationRule.minValueValidationFields), validationRule.maxValueValidationFields));
                        if (hasValue(validationRule.compareOperator) && hasValue(validationRule.compareError))
                            removeError(validationRule.compareError, concat(field, validationRule.compareValidationFields));
                    }
                }
                delete _rules[fieldForRule];
            }
        }
        removeErrorsOfField(field);
    };

    this.getRule = function (field)
    {
        return _rules[field];
    }

    this.apply = function (model, errorModel, fieldModel, changedFields, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems)
    {
        for (var field in _rulesAddedFor)
        {
            var rule = _rules[field];
            if (showAllErrors)
            {
                this.applyRule(rule, model, RuLeR.AllFields, fieldModel, errorModel, true, isAutoCompleteQuery, allowInvisibleListItems);
            }
            else
            {
                this.applyRule(rule, model, changedFields, fieldModel, errorModel, false, isAutoCompleteQuery, allowInvisibleListItems);
            }
        }

        for (var i = 0; i < changedFields.length; i++)
        {
            if (hasValue(changedFields[i]) && !isDefined(_rulesAddedFor[changedFields[i]]))
            {
                this.applyRule(_rules[changedFields[i]], model, RuLeR.AllFields, fieldModel, errorModel, true, isAutoCompleteQuery, allowInvisibleListItems);
            }
        }

        if (showAllErrors || changedFields && changedFields.length > 0 && changedFields[0])
        {
            for (var fieldWithoutIndex in _errors)
            {
                if (_errors.hasOwnProperty(fieldWithoutIndex))
                {
                    for (var field in _errors[fieldWithoutIndex])
                    {
                        var access = _rules[field] ? _rules[field].access : null;
                        if (_errors[fieldWithoutIndex].hasOwnProperty(field) && access != Access.Hidden && access != Access.Readonly)
                        {
                            errorModel[field] = _errors[fieldWithoutIndex][field];
                        }
                    }
                }
            }
        }

        for (var field in fieldModel)
        {
            if (fieldModel.hasOwnProperty(field) && !isDefined(_rules[field]))
                fieldModel[field] = { visible: true, editable: true, required: false };
        }

        for (var field in errorModel)
        {
            if (errorModel.hasOwnProperty(field) && (!isDefined(_errors[removeIndexes(field)]) || !isDefined(_errors[removeIndexes(field)][field])))
                delete errorModel[field];
        }
    };

    this.handleInvalidListItems = function (model, errorModel, fieldModel, changedFields, showAllErrors, isAutoCompleteQuery, allowInvisibleListItems)
    {
        for (var field in _rulesAddedFor)
        {
            var rule = _rules[field];
            if (showAllErrors)
            {
                this.handleInvalidListItemsOfField(rule, model, RuLeR.AllFields, fieldModel, errorModel, true, isAutoCompleteQuery, allowInvisibleListItems);
            }
            else
            {
                this.handleInvalidListItemsOfField(rule, model, changedFields, fieldModel, errorModel, false, isAutoCompleteQuery, allowInvisibleListItems);
            }
        }

        for (var i = 0; i < changedFields.length; i++)
        {
            if (hasValue(changedFields[i]) && !isDefined(_rulesAddedFor[changedFields[i]]))
            {
                this.handleInvalidListItemsOfField(_rules[changedFields[i]], model, RuLeR.AllFields, fieldModel, errorModel, true, isAutoCompleteQuery, allowInvisibleListItems);
            }
        }
    };

    function mergeRules(rule1, rule2)
    {
        var mergedRule = { field: rule1.field };

        for (var i = 0; i < rulePropertyNames.length; i++)
        {
            var propertyName = rulePropertyNames[i];

            if (rule2.hasOwnProperty(propertyName))
                defineProperty(mergedRule, propertyName, rule2);
            else if (rule1.hasOwnProperty(propertyName))
                defineProperty(mergedRule, propertyName, rule1);
        }

        var validationRule = undefined;
        for (var ruleProperty in rule2)
        {
            if (rule2.hasOwnProperty(ruleProperty) && ruleProperty != "field" && ruleProperty != "valueToSet" && rulePropertyNames.indexOf(ruleProperty) < 0)
            {
                if (!validationRule)
                    validationRule = {};
                defineProperty(validationRule, ruleProperty, rule2);
            }
        }

        if (isDefined(rule1.validationRules) || isDefined(validationRule))
        {
            if (!isDefined(validationRule))
            {
                mergedRule.validationRules = rule1.validationRules;
            }
            else if (!isDefined(rule1.validationRules))
            {
                mergedRule.validationRules = [validationRule];
            }
            else
            {
                mergedRule.validationRules = new Array();

                for (var j = 0; j < rule1.validationRules.length; j++)
                    mergedRule.validationRules.push(rule1.validationRules[j]);
                mergedRule.validationRules.push(validationRule);
            }
        }

        return mergedRule;

        function defineProperty(mergedRule, propertyName, rule)
        {
            Object.defineProperty(mergedRule, propertyName, { get: function() { return rule[propertyName]; } });
        }
    }

    this.applyRule = function (rule, model, changedFields, fieldModel, errorModel, showErrors, isAutoCompleteQuery, allowInvisibleListItems)
    {
        if (hasValue(rule))
        {
            var field = rule.field;

            if (!hasValue(fieldModel[field]))
                fieldModel[field] = new Object();
            switch (rule.access)
            {
                case Access.Hidden:
                    fieldModel[field].visible = false;
                    fieldModel[field].editable = false;
                    break;
                case Access.Readonly:
                    fieldModel[field].visible = true;
                    fieldModel[field].editable = false;
                    break;
                default:
                    fieldModel[field].visible = true;
                    fieldModel[field].editable = true;
                    break;
            }

            var fieldValue = ModelUtils.evaluateFieldValue(model, field);

            if (rule.access == Access.Required)
            {
                fieldModel[field].required = true;

                if (showErrors || hasChangedField(field, changedFields) || isErrorInErrorModel(errorModel, rule.requiredError, field))
                {
                    if (!_validator.required(fieldValue, rule.requiredInitialValue))
                        addError(rule.requiredError, [field]);
                    else
                        removeError(rule.requiredError, [field]);
                }
            }
            else
            {
                fieldModel[field].required = false;
            }

            if (hasValue(rule.decimalScale))
            {
                fieldModel[field].decimalScale = rule.decimalScale;
                fieldModel[field].isFixedDecimalFractionalDigits = rule.isFixedDecimalFractionalDigits;
            }
            else
            {
                delete fieldModel[field].decimalScale;
                delete fieldModel[field].isFixedDecimalFractionalDigits;
            }

            if (isDefined(rule.list))
            {
                var listChanged = false;

                if (!hasValue(fieldModel[field].list))
                {
                    listChanged = true;
                }
                else
                {
                    if (!hasValue(rule.list) || fieldModel[field].list.name != rule.list.name || !compareListItems(fieldModel[field].list.items, rule.list.items))
                        listChanged = true;
                }

                if (listChanged)
                {
                    fieldModel[field].list = rule.list;
                    fieldModel[field].listChanged = true;
                }
                fieldModel[field].listNullable = rule.listNullable && (rule.access != Access.Required || !hasValue(ModelUtils.evaluateFieldValue(model, field)));
                fieldModel[field].autoCompleteMinChars = rule.autoCompleteMinChars;

                if (!isAutoCompleteQuery && fieldModel[field].list && fieldModel[field].list.items)
                {
                    var isListItemsValidValue = undefined;
                    var isListItemsValid = function () { if (!isDefined(isListItemsValidValue)) { isListItemsValidValue = !hasValue(fieldValue) || _validator.isListItemValid(fieldValue, fieldModel[field].list.items); } return isListItemsValidValue; };
                    var isVisibleItemsValidValue = undefined;
                    var isVisibleItemsValid = function () { if (!isDefined(isVisibleItemsValidValue)) { isVisibleItemsValidValue = !hasValue(fieldValue) || _validator.isListItemValid(fieldValue, fieldModel[field].list.items, function (li) { return li.visible || li.visible == null || !li.disabled; }); } return isVisibleItemsValidValue; };

                    if (hasValue(rule.listItemError))
                    {
                        if (showErrors || hasChangedField(field, changedFields) || isErrorInErrorModel(errorModel, rule.listItemError, field) || listChanged || !allowInvisibleListItems)
                        {
                            if ((allowInvisibleListItems || fieldValue instanceof Array) && !isListItemsValid() || !allowInvisibleListItems && !isVisibleItemsValid())
                                addError(rule.listItemError, [field]);
                            else
                                removeError(rule.listItemError, [field]);
                        }
                    }
                }
            }
            else
            {
                delete fieldModel[field].list;
                delete fieldModel[field].listChanged;
                delete fieldModel[field].listNullable;
                delete fieldModel[field].autoCompleteMinChars;
            }

            if (hasValue(rule.maxLength) && rule.maxLength > 0)
            {
                fieldModel[field].maxLength = rule.maxLength;
            }
            else
            {
                delete fieldModel[field].maxLength;
            }

            if (hasValue(rule.validationRules))
            {
                delete fieldModel[field].maxValue;
                delete fieldModel[field].minValue;

                for (var i = 0; i < rule.validationRules.length; i++)
                {
                    var validationRule = rule.validationRules[i];

                    if (hasValue(validationRule.regex))
                    {
                        var regexMaxLength = getMaxLengthFromRegex(validationRule.regex);
                        if (hasValue(regexMaxLength))
                        {
                            if (!hasValue(fieldModel[field].maxLength) || regexMaxLength < fieldModel[field].maxLength)
                                fieldModel[field].maxLength = regexMaxLength;
                        }
                    }
                }
            }

            if (rule.access != Access.Hidden && rule.access != Access.Readonly)
            {
                if (hasValue(rule.maxLength) && hasValue(rule.maxLengthError))
                {
                    if (showErrors || hasChangedField(field, changedFields) || isErrorInErrorModel(errorModel, rule.maxLengthError, field))
                    {
                        if (hasValue(fieldValue) && !_validator.length(fieldValue, rule.maxLength))
                            addError(rule.maxLengthError, [field]);
                        else
                            removeError(rule.maxLengthError, [field]);
                    }
                }

                if (hasValue(rule.minLength) && hasValue(rule.minLengthError))
                {
                    if (showErrors || hasChangedField(field, changedFields) || isErrorInErrorModel(errorModel, rule.minLengthError, field))
                    {
                        if (hasValue(fieldValue) && !_validator.length(fieldValue, null, rule.minLength))
                            addError(rule.minLengthError, [field]);
                        else
                            removeError(rule.minLengthError, [field]);
                    }
                }

                if (hasValue(rule.validationRules))
                {
                    for (var i = 0; i < rule.validationRules.length; i++)
                    {
                        var validationRule = rule.validationRules[i];

                        if (hasValue(validationRule.regex) && hasValue(validationRule.regexError))
                        {
                            if (showErrors || hasChangedField(field, changedFields) || isErrorInErrorModel(errorModel, validationRule.regexError, field))
                            {
                                if (hasValue(fieldValue) && !_validator.regEx(fieldValue, validationRule.regex))
                                    addError(validationRule.regexError, [field]);
                                else
                                    removeError(validationRule.regexError, [field]);
                            }
                        }

                        if (hasValue(validationRule.rangeError))
                        {
                            var isRangeValidated = false;
                            var isRangeValid = true;
                            if (validationRule.hasOwnProperty("minValue"))
                            {
                                if (isDefined(validationRule.minValue) && (!fieldModel[field].minValue || validationRule.minValue > fieldModel[field].minValue))
                                    fieldModel[field].minValue = validationRule.minValue;

                                if (showErrors || hasChangedField(field, changedFields, validationRule.minValueValidationFields) || isErrorInErrorModel(errorModel, validationRule.rangeError, field))
                                {
                                    isRangeValidated = true;
                                    if (isDefined(validationRule.minValue) && hasValue(fieldValue) && !_validator.compare(fieldValue, CompareOperator.GreaterThanEqual, validationRule.minValue))
                                    {
                                        addError(validationRule.rangeError, concat(field, validationRule.minValueValidationFields));
                                        isRangeValid = false;
                                    }
                                }
                            }

                            if (validationRule.hasOwnProperty("maxValue"))
                            {
                                if (isDefined(validationRule.maxValue) && (!fieldModel[field].maxValue || validationRule.maxValue < fieldModel[field].maxValue))
                                    fieldModel[field].maxValue = validationRule.maxValue;

                                if (showErrors || hasChangedField(field, changedFields, validationRule.maxValueValidationFields) || isErrorInErrorModel(errorModel, validationRule.rangeError, field))
                                {
                                    isRangeValidated = true;
                                    if (isDefined(validationRule.maxValue) && hasValue(fieldValue) && !_validator.compare(fieldValue, CompareOperator.LessThanEqual, validationRule.maxValue))
                                    {
                                        addError(validationRule.rangeError, concat(field, validationRule.maxValueValidationFields));
                                        isRangeValid = false;
                                    }
                                }
                            }
                            if (isRangeValidated && isRangeValid)
                                removeError(validationRule.rangeError, concat(concat(field, validationRule.minValueValidationFields), validationRule.maxValueValidationFields));
                        }

                        if (hasValue(validationRule.compareOperator) && validationRule.hasOwnProperty("valueToCompare") && hasValue(validationRule.compareError))
                        {
                            if (isDefined(validationRule.valueToCompare) && (validationRule.compareOperator == CompareOperator.GreaterThan || validationRule.compareOperator == CompareOperator.GreaterThanEqual))
                            {
                                if (!fieldModel[field].minValue || validationRule.valueToCompare > fieldModel[field].minValue)
                                    fieldModel[field].minValue = validationRule.valueToCompare;
                            }
                            if (isDefined(validationRule.valueToCompare) && (validationRule.compareOperator == CompareOperator.LessThan || validationRule.compareOperator == CompareOperator.LessThanEqual))
                            {
                                if (!fieldModel[field].maxValue || validationRule.valueToCompare < fieldModel[field].maxValue)
                                    fieldModel[field].maxValue = validationRule.valueToCompare;
                            }

                            if (showErrors || hasChangedField(field, changedFields, validationRule.compareValidationFields) || isErrorInErrorModel(errorModel, validationRule.compareError, field))
                            {
                                if (isDefined(validationRule.valueToCompare) && hasValue(fieldValue) && !_validator.compare(fieldValue, validationRule.compareOperator, validationRule.valueToCompare))
                                    addError(validationRule.compareError, concat(field, validationRule.compareValidationFields));
                                else
                                    removeError(validationRule.compareError, concat(field, validationRule.compareValidationFields));
                            }
                        }
                    }
                }
            }
        }
    }

    this.handleInvalidListItemsOfField = function (rule, model, changedFields, fieldModel, errorModel, showErrors, isAutoCompleteQuery, allowInvisibleListItems)
    {
        if (hasValue(rule))
        {
            var field = rule.field;

            if (!hasValue(fieldModel[field]))
                fieldModel[field] = new Object();

            var fieldValue = ModelUtils.evaluateFieldValue(model, field);

            if (isDefined(rule.list))
            {
                var listChanged = fieldModel[field].listChanged;

                if (!isAutoCompleteQuery && fieldModel[field].list && fieldModel[field].list.items)
                {
                    var isListItemsValidValue = undefined;
                    var isListItemsValid = function () { if (!isDefined(isListItemsValidValue)) { isListItemsValidValue = !hasValue(fieldValue) || _validator.isListItemValid(fieldValue, fieldModel[field].list.items); } return isListItemsValidValue; };
                    var isVisibleItemsValidValue = undefined;
                    var isVisibleItemsValid = function () { if (!isDefined(isVisibleItemsValidValue)) { isVisibleItemsValidValue = !hasValue(fieldValue) || _validator.isListItemValid(fieldValue, fieldModel[field].list.items, function (li) { return li.visible || li.visible == null || !li.disabled; }); } return isVisibleItemsValidValue; };

                    if (hasChangedField(field, changedFields) || listChanged && !hasChangedField(field, this.changedFieldsOfCurrentRun) || !allowInvisibleListItems)
                    {
                        if (allowInvisibleListItems && !isListItemsValid() || !allowInvisibleListItems && !isVisibleItemsValid())
                        {
                            if (fieldValue instanceof Array)
                            {
                                var newValue = new Array();
                                for (var i = 0; i < fieldValue.length; i++)
                                {
                                    if (_validator.isListItemValid(fieldValue[i], fieldModel[field].list.items, function (li) { return allowInvisibleListItems || li.visible || li.visible == null || !li.disabled; }))
                                        newValue.push(fieldValue[i]);
                                }
                                if (ModelUtils.setFieldValue(model, field, newValue))
                                    this.changedFieldsOfCurrentRun.push(field);
                            }
                            else
                            {
                                if (ModelUtils.setFieldValue(model, field))
                                    this.changedFieldsOfCurrentRun.push(field);
                            }
                        }
                    }
                }
            }
        }
    }

    function hasChangedField(field, changedFields, additionalFields)
    {
        if (changedFields == RuLeR.AllFields)
            return true;

        for (var i = 0; i < changedFields.length; i++)
        {
            if (isFieldChanged(field, changedFields[i]))
                return true;

            if (hasValue(additionalFields))
            {
                for (var j = 0; j < additionalFields.length; j++)
                {
                    if (isFieldChanged(additionalFields[j], changedFields[i]))
                        return true;
                }
            }
        }
        return false;
    }

    this.isFieldChanged = isFieldChanged;
    function isFieldChanged(field, changedField)
    {
        return field == changedField || field.indexOf(changedField) == 0 && (field[changedField.length] == "." || field[changedField.length] == "[");
    }

    function compareListItems(items1, items2)
    {
        return compareArrays(items1, items2, function (listItem1, listItem2)
        {
            if (listItem1.items && listItem1.items.length > 0)
                return compareListItems(listItem1.items, listItem2.items);
            return listItem1.value == listItem2.value && listItem1.text == listItem2.text && listItem1.disabled == listItem2.disabled && listItem1.visible == listItem2.visible;
        });
    }

    function compareArrays(array1, array2, compareFunc)
    {
        if (!hasValue(array1) && !hasValue(array2))
            return true;

        if (!hasValue(array1) || !hasValue(array2))
            return false;

        if (array1.length != array2.length)
            return false;

        for (var i = 0; i < array1.length; i++)
        {
            if (!compareFunc(array1[i], array2[i]))
                return false;
        }

        return true;
    }

    var arrayConstructor = (new Array).constructor;
    function concat(value, array)
    {
        var result = new Array();
        if (value.constructor == arrayConstructor)
        {
            for (var i = 0; i < value.length; i++)
            {
                result.push(value[i]);
            }
        }
        else
        {
            result.push(value);
        }
        if (array)
        {
            for (var i = 0; i < array.length; i++)
            {
                result.push(array[i]);
            }
        }
        return result;
    }

    function getMaxLengthFromRegex(regex)
    {
        if (hasValue(regex) && regex.indexOf("\\d{") == 0 && regex.indexOf("}") == regex.length - 1)
        {
            var regexMaxLengthString = regex.substring("\\d{".length, regex.indexOf("}"));
            if (isFinite(regexMaxLengthString))
            {
                return parseInt(regexMaxLengthString);
            }
        }

        return null;
    }

    this.addError = function (error)
    {
        addErrorImpl(error);
    }
    function addError(errorMessage, fields)
    {
        addErrorImpl({ message: errorMessage, fields: fields });
    }
    function addErrorImpl(error)
    {
        for (var i = 0; i < error.fields.length; i++)
        {
            var field = error.fields[i];

            var rule = _rules[field];
            if (!hasValue(rule) || rule.access != Access.Hidden && rule.access != Access.Readonly)
            {
                var fieldWithoutIndexes = removeIndexes(field);
                if (!hasValue(_errors[fieldWithoutIndexes]))
                    _errors[fieldWithoutIndexes] = new Object();

                var errorsOfField = _errors[fieldWithoutIndexes][field];
                if (hasValue(errorsOfField))
                {
                    var hasError = false;
                    for (var j = 0; j < errorsOfField.length; j++)
                    {
                        if (errorsOfField[j].message.identifier == error.message.identifier && errorsOfField[j].message.text == error.message.text)
                        {
                            hasError = true;
                        }
                    }
                    if (!hasError)
                        errorsOfField.push(error);
                }
                else
                {
                    _errors[fieldWithoutIndexes][field] = [error];
                }
            }
        }
    }

    function isErrorInErrorModel(errorModel, errorMessage, field)
    {
        if (hasValue(errorMessage))
        {
            var errors = errorModel[field];
            if (hasValue(errors))
            {
                for (var j = 0; j < errors.length; j++)
                {
                    if (errors[j].message.identifier == errorMessage.identifier && errors[j].message.text == errorMessage.text)
                        return true;
                }
            }
        }

        return false;
    }
    this.removeError = removeError;
    function removeError(errorMessage, fields, variableId)
    {
        for (var i = 0; i < fields.length; i++)
        {
            var field = fields[i];
            var fieldWithoutIndexes = removeIndexes(field);
            if (hasValue(_errors[fieldWithoutIndexes]))
            {
                var actualFields = field == fieldWithoutIndexes ? Object.getOwnPropertyNames(_errors[fieldWithoutIndexes]) : [field];
                for (var fi = 0; fi < actualFields.length; fi++)
                {
                    var errorsOfField = _errors[fieldWithoutIndexes][actualFields[fi]];
                    if (hasValue(errorsOfField))
                    {
                        for (var j = 0; j < errorsOfField.length; j++)
                        {
                            if ((hasValue(errorMessage) && errorsOfField[j].message && errorsOfField[j].message.identifier == errorMessage.identifier && errorsOfField[j].message.text == errorMessage.text
                                || isDefined(variableId)) && errorsOfField[j].variableId == variableId)
                            {
                                var fieldIndex = errorsOfField[j].fields.indexOf(actualFields[fi]);
                                if (fieldIndex >= 0)
                                    errorsOfField[j].fields.splice(fieldIndex, 1);
                                errorsOfField.splice(j, 1);
                                j--;
                            }
                        }
                        if (errorsOfField.length == 0)
                            delete _errors[fieldWithoutIndexes][actualFields[fi]];
                    }
                }
            }
        }
    }

    this.removeErrorByVariableId = removeErrorByVariableId;
    function removeErrorByVariableId(variableId, fields)
    {
        for (var i = 0; i < fields.length; i++)
        {
            var field = fields[i];
            var fieldWithoutIndexes = removeIndexes(field);
            if (hasValue(_errors[fieldWithoutIndexes]))
            {
                var errorsOfField = _errors[fieldWithoutIndexes][field];
                if (hasValue(errorsOfField))
                {
                    for (var j = 0; j < errorsOfField.length; j++)
                    {
                        if (errorsOfField[j].variableId == variableId)
                        {
                            var fieldIndex = errorsOfField[j].fields.indexOf(field);
                            if (fieldIndex >= 0)
                                errorsOfField[j].fields.splice(fieldIndex, 1);
                            errorsOfField.splice(j, 1);
                            j--;
                        }
                    }
                    if (errorsOfField.length == 0)
                        delete _errors[fieldWithoutIndexes][field];
                }
            }
        }
    }

    function removeErrorsOfField(field)
    {
        var fieldWithoutIndexes = removeIndexes(field);
        if (hasValue(_errors[fieldWithoutIndexes]))
        {
            delete _errors[fieldWithoutIndexes][field];
            if (Object.getOwnPropertyNames(_errors[fieldWithoutIndexes]).length == 0)
                delete _errors[fieldWithoutIndexes];
        }
    }

    this.removeIndexes = removeIndexes;
    function removeIndexes(field)
    {
        if (field == null)
            return null;

        var isArrayIndex = false;
        var fieldWithoutIndexes = "";
        for (var i = 0; i < field.length; i++)
        {
            if (field[i] == ']')
                isArrayIndex = false;

            if (!isArrayIndex)
                fieldWithoutIndexes += field[i];

            if (field[i] == '[')
                isArrayIndex = true;
        }
        return fieldWithoutIndexes;
    }

    function isDefined(value)
    {
        return typeof (value) != "undefined";
    }

    function hasValue(value)
    {
        return isDefined(value) && value != null;
    }

    function format(field, value) {
        if (valueFormatter) {
            return valueFormatter(field, value);
        }
        return value;
    }
};

var AbortException = function () { };

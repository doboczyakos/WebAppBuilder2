var ModelUtils = function ()
{
    var ModelUtils = function ()
    {
    };

    ModelUtils.prototype.setFieldValue = function (model, field, valueToSet, log)
    {
        var oldValue = this.evaluateFieldValue(model, field);
        if (oldValue != valueToSet)
        {
            setModelValue(model, field, valueToSet);

            const valueToSetJson = JSON.stringify(valueToSet);
            if (JSON.stringify(oldValue) != valueToSetJson)
            {
                if (log)
                    console.log("Value of " + field + " is changing from:", oldValue, "to:", JSON.parse(valueToSetJson));
                return true;
            }
        }
        return false;
    };

    ModelUtils.prototype.evaluateFieldValue = function (model, field)
    {
        var fieldValue = model;

        var fieldParts = field.split('.');

        for (var i = 0; i < fieldParts.length && hasValue(fieldValue); i++)
        {
            var fieldPart = fieldParts[i];
            var indexPosition = fieldPart.indexOf('[');
            if (indexPosition > 0 && fieldPart.indexOf(']') > indexPosition)
            {
                var fieldPartIndexedObject = fieldPart.substring(0, indexPosition);
                fieldValue = fieldValue[fieldPartIndexedObject];

                if (hasValue(fieldValue))
                {
                    var index = parseInt(fieldPart.substring(indexPosition + 1, fieldPart.indexOf(']')));
                    fieldValue = fieldValue[index];
                }
            }
            else
            {
                fieldValue = fieldValue[fieldPart];
            }
        }

        if (!hasValue(fieldValue))
            fieldValue = null;

        return fieldValue;
    };

    function setModelValue(model, field, value)
    {
        var fieldParts = field.split('.');

        for (var i = 0; i < fieldParts.length; i++)
        {
            var fieldPart = fieldParts[i];
            var indexPosition = fieldPart.indexOf('[');
            if (indexPosition > 0 && fieldPart.indexOf(']') > indexPosition)
            {
                var fieldPartIndexedObject = fieldPart.substring(0, indexPosition);
                if (!hasValue(model[fieldPartIndexedObject]))
                    model[fieldPartIndexedObject] = new Array();

                var indexStr = fieldPart.substring(indexPosition + 1, fieldPart.indexOf(']'));
                if (isFinite(indexStr))
                {
                    var index = parseInt(indexStr);

                    for (var i2 = 0; i2 < index; i2++)
                    {
                        if (!isDefined(model[fieldPartIndexedObject][i2]))
                            model[fieldPartIndexedObject][i2] = null;
                    }

                    if (i == fieldParts.length - 1)
                    {
                        model[fieldPartIndexedObject][index] = value;
                    }
                    else
                    {
                        if (!hasValue(model[fieldPartIndexedObject][index]))
                            model[fieldPartIndexedObject][index] = new Object();
                        model = model[fieldPartIndexedObject][index];
                    }
                }
                else
                {
                    i = fieldParts.length;
                }
            }
            else
            {
                if (i == fieldParts.length - 1)
                {
                    model[fieldPart] = value;
                }
                else
                {
                    if (!hasValue(model[fieldPart]))
                        model[fieldPart] = new Object();
                    model = model[fieldPart];
                }
            }
        }
    }

    ModelUtils.prototype.clone = function (value)
    {
        if (!value)
            return value;

        return parseDates(JSON.parse(JSON.stringify(value)));
    };

    ModelUtils.prototype.coalesce = function(value, defaultValue)
    {
        return value == null ? defaultValue : value;
    };

    ModelUtils.prototype.parseDates = parseDates;
    function parseDates(model)
    {
        if (model && typeof (model) == "object")
        {
            const propertyNames = Object.getOwnPropertyNames(model);
            for (let i = 0; i < propertyNames.length; i++) {
                const propertyName = propertyNames[i];
                if (model[propertyName] && typeof (model[propertyName]) == "object")
                    model[propertyName] = parseDates(model[propertyName]);
                else if (typeof (model[propertyName]) == "string") {
                    if (/[0-9]{1,4}\-[0-9]{1,2}\-[0-9]{1,2}T[0-9]{1,2}\:[0-9]{1,2}\:[0-9]{1,2}\.[0-9]{7}[\-\+]{1}[0-9]{1,2}\:[0-9]{1,2}/.test(model[propertyName])) {
                        const dateTime = Date.parse(model[propertyName]);
                        if (!isNaN(dateTime))
                            model[propertyName] = new Date(dateTime);
                    }
                    else {
                        let dateGroups = /([0-9]{1,4})\-([0-9]{1,2})\-([0-9]{1,2})/.exec(model[propertyName]);
                        if (dateGroups && dateGroups.length == 4)
                            model[propertyName] = new Date(dateGroups[1], dateGroups[2] - 1, dateGroups[3]);
                    }
                }
            }
        }
        return model;
    }

    ModelUtils.prototype.moment = function () {
        return new Date();
    };

    ModelUtils.prototype.momentDuration = function () {
        return new Duration(arguments[0]);
    };

    function isDefined(value)
    {
        return typeof (value) != "undefined";
    }

    function hasValue(value)
    {
        return isDefined(value) && value != null;
    }

    var instance;
    if (!instance)
        instance = new ModelUtils();
    return instance;
}();

class Duration {
    constructor(milliseconds) {
        this.milliseconds = milliseconds;
    }

    asDays() {
        return this.milliseconds / (24 * 60 * 60000);
    }
    days() {
        return parseInt(this.asDays());
    }

    asHours() {
        return this.milliseconds / (60 * 60000);
    }
    hours() {
        return parseInt(this.asHours());
    }

    asMinutes() {
        return this.milliseconds / (60000);
    }
    minutes() {
        return parseInt(this.asMinutes());
    }

    asSeconds() {
        return this.milliseconds / 1000;
    }
    seconds() {
        return parseInt(this.asSeconds());
    }

    asMilliseconds() {
        return this.milliseconds;
    }
    milliseconds() {
        return parseInt(this.asMilliseconds());
    }
}
